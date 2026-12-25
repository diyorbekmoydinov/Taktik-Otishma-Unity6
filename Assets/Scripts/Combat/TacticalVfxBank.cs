using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// WarFX va Hessburg H70 Rocket prefab'larini URP muhitida xatosiz, to'rtburchaksiz
/// va 60 FPS pool (qayta ishlatish) bilan boshqaruvchi VFX tizimi.
/// </summary>
public static class TacticalVfxBank
{
    private sealed class VfxAutoHide : MonoBehaviour
    {
        private float remaining;

        public void Arm(float delay)
        {
            remaining = delay;
            enabled = true;
        }

        void Update()
        {
            remaining -= Time.deltaTime;
            if (remaining <= 0f)
            {
                enabled = false;
                gameObject.SetActive(false);
            }
        }
    }

    private sealed class ExplosionLightFade : MonoBehaviour
    {
        private Light flashLight;
        private float peakIntensity;
        private float duration;
        private float age;

        public static void Spawn(Vector3 pos, Color color, float intensity, float range, float lifeSeconds)
        {
            GameObject go = new GameObject("ExplosionFlashLight");
            go.transform.position = pos + Vector3.up * 0.35f;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            ExplosionLightFade fade = go.AddComponent<ExplosionLightFade>();
            fade.flashLight = l;
            fade.peakIntensity = intensity;
            fade.duration = Mathf.Max(0.15f, lifeSeconds);
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            if (flashLight != null)
            {
                float flicker = 0.88f + 0.12f * Mathf.Sin(age * 46f);
                flashLight.intensity = peakIntensity * (1f - t) * (1f - t) * flicker;
            }
            if (t >= 1f) Destroy(gameObject);
        }
    }

    private sealed class TimedFireDecay : MonoBehaviour
    {
        private ParticleSystem[] systems;
        private Light fireLight;
        private float baseLightIntensity;
        private float burnDuration;
        private float fadeOutDuration;
        private float age;
        private bool stoppedEmission;

        public void Init(ParticleSystem[] psList, Light lightComp, float burnSec, float fadeSec)
        {
            systems = psList;
            fireLight = lightComp;
            baseLightIntensity = lightComp != null ? lightComp.intensity : 0f;
            burnDuration = Mathf.Max(0.4f, burnSec);
            fadeOutDuration = Mathf.Max(0.5f, fadeSec);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (!stoppedEmission && age >= burnDuration)
            {
                stoppedEmission = true;
                if (systems != null)
                {
                    for (int i = 0; i < systems.Length; i++)
                    {
                        if (systems[i] != null) systems[i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
                    }
                }
            }
            if (fireLight != null)
            {
                float flicker = 0.82f + 0.18f * Mathf.Sin(age * 24f + 0.7f) + 0.10f * Mathf.Cos(age * 39f);
                if (!stoppedEmission)
                {
                    fireLight.intensity = baseLightIntensity * flicker;
                }
                else
                {
                    float ft = Mathf.Clamp01((age - burnDuration) / fadeOutDuration);
                    fireLight.intensity = baseLightIntensity * (1f - ft) * flicker;
                }
            }
            if (age >= burnDuration + fadeOutDuration)
            {
                Destroy(gameObject);
            }
        }
    }

    private struct PooledVfxSlot
    {
        public GameObject Go;
        public ParticleSystem[] Systems;
        public VfxAutoHide AutoHide;
    }

    private static GameObject fpsMuzzlePrefab;
    private static GameObject worldMuzzlePrefab;
    private static GameObject impactConcretePrefab;
    private static GameObject impactMetalPrefab;
    private static GameObject explosionDronePrefab;
    private static GameObject explosionRocketPrefab;
    private static GameObject explosionGrenadePrefab;
    private static GameObject hydraRocketPrefab;
    private static GameObject ambientFirePrefab;
    private static GameObject ambientSmokePlumePrefab;

    private static readonly PooledVfxSlot[] fpsMuzzlePool = new PooledVfxSlot[4];
    private static readonly PooledVfxSlot[] worldMuzzlePool = new PooledVfxSlot[4];
    private static readonly PooledVfxSlot[] impactConcretePool = new PooledVfxSlot[6];
    private static readonly PooledVfxSlot[] impactMetalPool = new PooledVfxSlot[6];

    private static int nextFpsMuzzleIdx;
    private static int nextWorldMuzzleIdx;
    private static int nextConcreteIdx;
    private static int nextMetalIdx;

    private static Shader cachedUrpParticleUnlit;
    private static Texture2D cachedSoftSmokeTex;
    private static Material cachedVolumetricDarkSmokeMat;
    private static Material cachedVolumetricLightSmokeMat;
    private static Material cachedVolumetricFlameMat;
    private static readonly Dictionary<Material, Material> fallbackMaterials = new Dictionary<Material, Material>(32);
    private static float lastImpactTime = -10f;
    private static bool combatPoolsPrewarmed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        fpsMuzzlePrefab = null;
        worldMuzzlePrefab = null;
        impactConcretePrefab = null;
        impactMetalPrefab = null;
        explosionDronePrefab = null;
        explosionRocketPrefab = null;
        explosionGrenadePrefab = null;
        hydraRocketPrefab = null;
        ambientFirePrefab = null;
        ambientSmokePlumePrefab = null;

        ClearPool(fpsMuzzlePool);
        ClearPool(worldMuzzlePool);
        ClearPool(impactConcretePool);
        ClearPool(impactMetalPool);
        nextFpsMuzzleIdx = 0;
        nextWorldMuzzleIdx = 0;
        nextConcreteIdx = 0;
        nextMetalIdx = 0;

        cachedUrpParticleUnlit = null;
        cachedSoftSmokeTex = null;
        cachedVolumetricDarkSmokeMat = null;
        cachedVolumetricLightSmokeMat = null;
        cachedVolumetricFlameMat = null;
        fallbackMaterials.Clear();
        lastImpactTime = -10f;
        combatPoolsPrewarmed = false;
    }

    public static void PrewarmCombatPools()
    {
        if (combatPoolsPrewarmed) return;
        combatPoolsPrewarmed = true;

        PrewarmMuzzleSlots(fpsMuzzlePool, LoadPrefab(ref fpsMuzzlePrefab, "VFX/WFX_MuzzleFlash_FPS"), true, fpsMuzzlePool.Length);
        PrewarmMuzzleSlots(worldMuzzlePool, LoadPrefab(ref worldMuzzlePrefab, "VFX/WFX_MuzzleFlash_World"), false, worldMuzzlePool.Length);
        PrewarmImpactSlots(impactConcretePool, LoadPrefab(ref impactConcretePrefab, "VFX/WFX_Impact_Concrete"), false, impactConcretePool.Length);
        PrewarmImpactSlots(impactMetalPool, LoadPrefab(ref impactMetalPrefab, "VFX/WFX_Impact_Metal"), true, impactMetalPool.Length);
    }

    private static void PrewarmMuzzleSlots(PooledVfxSlot[] pool, GameObject prefab, bool fpsView, int count)
    {
        if (prefab == null || pool == null) return;
        int n = Mathf.Min(count, pool.Length);
        for (int i = 0; i < n; i++)
        {
            if (pool[i].Go == null)
            {
                InitMuzzleSlot(ref pool[i], prefab, fpsView);
            }
            if (pool[i].Go != null)
            {
                pool[i].Go.SetActive(false);
            }
        }
    }

    private static void PrewarmImpactSlots(PooledVfxSlot[] pool, GameObject prefab, bool isMetal, int count)
    {
        if (prefab == null || pool == null) return;
        int n = Mathf.Min(count, pool.Length);
        for (int i = 0; i < n; i++)
        {
            if (pool[i].Go == null)
            {
                InitImpactSlot(ref pool[i], prefab, isMetal);
            }
            if (pool[i].Go != null)
            {
                pool[i].Go.SetActive(false);
            }
        }
    }

    private static void ClearPool(PooledVfxSlot[] pool)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i] = default;
        }
    }

    public static bool SpawnMuzzleFlash(Transform parent, Vector3 localPos, Quaternion localRot, float scale = 0.42f, bool fpsView = true)
    {
        GameObject prefab = fpsView
            ? LoadPrefab(ref fpsMuzzlePrefab, "VFX/WFX_MuzzleFlash_FPS")
            : LoadPrefab(ref worldMuzzlePrefab, "VFX/WFX_MuzzleFlash_World");
        if (prefab == null) return false;

        PooledVfxSlot[] pool = fpsView ? fpsMuzzlePool : worldMuzzlePool;
        int idx = fpsView
            ? (nextFpsMuzzleIdx++ % pool.Length)
            : (nextWorldMuzzleIdx++ % pool.Length);

        ref PooledVfxSlot slot = ref pool[idx];
        if (slot.Go == null)
        {
            InitMuzzleSlot(ref slot, prefab, fpsView);
        }

        if (parent != null)
        {
            if (slot.Go.transform.parent != parent)
            {
                slot.Go.transform.SetParent(parent, false);
            }
            slot.Go.transform.localPosition = localPos;
            slot.Go.transform.localRotation = localRot * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            Vector3 ps = parent.lossyScale;
            slot.Go.transform.localScale = new Vector3(
                scale / Mathf.Max(0.01f, Mathf.Abs(ps.x)),
                scale / Mathf.Max(0.01f, Mathf.Abs(ps.y)),
                scale / Mathf.Max(0.01f, Mathf.Abs(ps.z)));
        }
        else
        {
            if (slot.Go.transform.parent != null)
            {
                slot.Go.transform.SetParent(null, false);
            }
            slot.Go.transform.position = localPos;
            slot.Go.transform.rotation = localRot * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            slot.Go.transform.localScale = Vector3.one * scale;
        }
        ReplaySlot(ref slot);
        if (slot.AutoHide != null)
        {
            slot.AutoHide.Arm(fpsView ? 0.045f : 0.065f);
        }
        return true;
    }

    public static bool SpawnBulletImpact(Vector3 point, Vector3 normal, bool isMetal = false, float scale = 0.75f)
    {
        GameObject prefab = isMetal
            ? LoadPrefab(ref impactMetalPrefab, "VFX/WFX_Impact_Metal")
            : LoadPrefab(ref impactConcretePrefab, "VFX/WFX_Impact_Concrete");
        if (prefab == null) return false;

        if (Time.time - lastImpactTime < 0.055f)
        {
            return true;
        }
        lastImpactTime = Time.time;

        PooledVfxSlot[] pool = isMetal ? impactMetalPool : impactConcretePool;
        int idx = isMetal
            ? (nextMetalIdx++ % pool.Length)
            : (nextConcreteIdx++ % pool.Length);

        ref PooledVfxSlot slot = ref pool[idx];
        if (slot.Go == null)
        {
            InitImpactSlot(ref slot, prefab, isMetal);
        }

        Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
        if (slot.Go.transform.parent != null) slot.Go.transform.SetParent(null, false);
        slot.Go.transform.position = point + n * 0.02f;
        slot.Go.transform.rotation = Quaternion.LookRotation(n);
        slot.Go.transform.localScale = Vector3.one * scale;
        ReplaySlot(ref slot);
        return true;
    }

    private static void InitMuzzleSlot(ref PooledVfxSlot slot, GameObject prefab, bool fpsView)
    {
        GameObject go = Object.Instantiate(prefab);
        go.name = fpsView ? "PooledMuzzleFPS" : "PooledMuzzleWorld";
        PrepareVfxInstance(go, removeAllLights: true, forceOneShot: true, disableMonoBehaviours: true);
        if (fpsView)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name.Equals("Glow", System.StringComparison.OrdinalIgnoreCase))
                {
                    t.gameObject.SetActive(false);
                }
            }
        }
        slot.Go = go;
        slot.Systems = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int p = 0; p < slot.Systems.Length; p++)
        {
            ParticleSystem ps = slot.Systems[p];
            if (ps == null) continue;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.duration = 0.05f;
            main.startLifetime = 0.042f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        }
        slot.AutoHide = go.AddComponent<VfxAutoHide>();
    }

    private static void InitImpactSlot(ref PooledVfxSlot slot, GameObject prefab, bool isMetal)
    {
        GameObject go = Object.Instantiate(prefab);
        go.name = isMetal ? "PooledImpactMetal" : "PooledImpactConcrete";
        PrepareVfxInstance(go, removeAllLights: true, forceOneShot: true, disableMonoBehaviours: true);
        slot.Go = go;
        slot.Systems = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int p = 0; p < slot.Systems.Length; p++)
        {
            ParticleSystem ps = slot.Systems[p];
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    public static bool SpawnDroneExplosion(Vector3 pos, float scale = 1.25f)
    {
        BallisticPool.ClearHolesNear(pos, Mathf.Max(2.2f, scale * 2.8f));
        GameObject prefab = LoadPrefab(ref explosionDronePrefab, "VFX/WFX_Explosion_Drone");
        if (prefab == null) return false;

        // 1. Asosiy WarFX dron portlashi + yorqin olovli yadro (Grenade fireball) + to'q sariq chaqnash nuri:
        GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
        go.transform.localScale = Vector3.one * (scale * 1.15f);
        PrepareVfxInstance(go, removeAllLights: true, forceOneShot: true, disableMonoBehaviours: true);
        ReplaySystems(go.GetComponentsInChildren<ParticleSystem>(true));
        Object.Destroy(go, 3.2f);

        GameObject corePrefab = LoadPrefab(ref explosionGrenadePrefab, "VFX/WFX_Explosion_Grenade");
        if (corePrefab != null)
        {
            GameObject core = Object.Instantiate(corePrefab, pos, Quaternion.identity);
            core.transform.localScale = Vector3.one * (scale * 0.78f);
            PrepareVfxInstance(core, removeAllLights: true, forceOneShot: true, disableMonoBehaviours: true);
            ReplaySystems(core.GetComponentsInChildren<ParticleSystem>(true));
            Object.Destroy(core, 3.0f);
        }

        ExplosionLightFade.Spawn(pos, new Color(1.0f, 0.56f, 0.14f), 22f * Mathf.Clamp(scale, 0.8f, 2.5f), 16f * Mathf.Clamp(scale, 0.8f, 2.2f), 0.52f);
        SpawnTimedExplosionFire(pos, scale * 0.92f, burnSeconds: 2.2f, snapToGround: false, attachTo: null);
        return true;
    }

    public static bool SpawnRocketExplosion(Vector3 pos, float scale = 1.85f)
    {
        BallisticPool.ClearHolesNear(pos, Mathf.Max(3.2f, scale * 3.4f));
        GameObject prefab = LoadPrefab(ref explosionRocketPrefab, "VFX/WFX_Explosion_Rocket");
        if (prefab == null) return false;

        GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
        go.transform.localScale = Vector3.one * (scale * 1.10f);
        PrepareVfxInstance(go, removeAllLights: true, forceOneShot: true, disableMonoBehaviours: true);
        ReplaySystems(go.GetComponentsInChildren<ParticleSystem>(true));
        Object.Destroy(go, 4.0f);

        // Ikkinchi olov shari qatlami (yorqin alanga + quyuq qora tutun uchun):
        GameObject fireCore = LoadPrefab(ref explosionGrenadePrefab, "VFX/WFX_Explosion_Grenade");
        if (fireCore != null)
        {
            GameObject core = Object.Instantiate(fireCore, pos + Vector3.up * 0.25f, Quaternion.identity);
            core.transform.localScale = Vector3.one * (scale * 0.88f);
            PrepareVfxInstance(core, removeAllLights: true, forceOneShot: true, disableMonoBehaviours: true);
            ReplaySystems(core.GetComponentsInChildren<ParticleSystem>(true));
            Object.Destroy(core, 3.5f);
        }

        ExplosionLightFade.Spawn(pos, new Color(1.0f, 0.50f, 0.10f), 32f * Mathf.Clamp(scale * 0.65f, 0.8f, 2.4f), 22f * Mathf.Clamp(scale * 0.65f, 0.8f, 2.2f), 0.72f);
        SpawnTimedExplosionFire(pos, Mathf.Clamp(scale * 0.72f, 0.85f, 1.95f), burnSeconds: 5.0f, snapToGround: true, attachTo: null);
        return true;
    }

    public static bool SpawnGrenadeExplosion(Vector3 pos, float scale = 1.35f)
    {
        BallisticPool.ClearHolesNear(pos, Mathf.Max(2.6f, scale * 3.0f));
        GameObject prefab = LoadPrefab(ref explosionGrenadePrefab, "VFX/WFX_Explosion_Grenade");
        if (prefab == null) return false;

        GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
        go.transform.localScale = Vector3.one * (scale * 1.15f);
        PrepareVfxInstance(go, removeAllLights: true, forceOneShot: true, disableMonoBehaviours: true);
        ReplaySystems(go.GetComponentsInChildren<ParticleSystem>(true));
        Object.Destroy(go, 3.6f);

        ExplosionLightFade.Spawn(pos, new Color(1.0f, 0.54f, 0.12f), 26f * Mathf.Clamp(scale * 0.8f, 0.8f, 2.0f), 18f, 0.58f);
        SpawnTimedExplosionFire(pos, Mathf.Clamp(scale * 0.68f, 0.75f, 1.45f), burnSeconds: 3.6f, snapToGround: true, attachTo: null);
        return true;
    }

    public static GameObject SpawnTimedExplosionFire(Vector3 worldPos, float scale, float burnSeconds = 3.5f, bool snapToGround = true, Transform attachTo = null)
    {
        Vector3 spawnPos = worldPos;
        if (snapToGround && attachTo == null)
        {
            if (Physics.Raycast(worldPos + Vector3.up * 0.45f, Vector3.down, out RaycastHit gHit, 4.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                spawnPos = gHit.point + Vector3.up * 0.06f;
            }
        }

        float clampedScale = Mathf.Clamp(scale, 0.35f, 2.4f);
        GameObject root = new GameObject("Volumetric_BlastFireSmoke");
        if (attachTo != null)
        {
            root.transform.SetParent(attachTo, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
        }
        else
        {
            root.transform.position = spawnPos;
            root.transform.rotation = Quaternion.identity;
        }

        // 1. Real yumshoq ko'tariluvchi qora-kulrang hajmli tutun (URP AlphaBlend, to'rtburchaksiz!):
        GameObject smokeGo = new GameObject("BlastVolumetricSmoke");
        smokeGo.transform.SetParent(root.transform, false);
        smokeGo.transform.localPosition = new Vector3(0f, 0.25f * clampedScale, 0f);
        ParticleSystem smokePs = smokeGo.AddComponent<ParticleSystem>();
        smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule smMain = smokePs.main;
        smMain.loop = true;
        smMain.playOnAwake = false;
        smMain.duration = 2.0f;
        smMain.startLifetime = new ParticleSystem.MinMaxCurve(1.45f, 2.55f);
        smMain.startSpeed = new ParticleSystem.MinMaxCurve(1.3f * clampedScale, 2.9f * clampedScale);
        smMain.startSize = new ParticleSystem.MinMaxCurve(0.85f * clampedScale, 1.75f * clampedScale);
        smMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        smMain.gravityModifier = -0.22f;
        smMain.maxParticles = 28;
        smMain.simulationSpace = ParticleSystemSimulationSpace.World;
        smMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.14f, 0.14f, 0.15f, 0.68f),
            new Color(0.24f, 0.23f, 0.22f, 0.52f));

        ParticleSystem.EmissionModule smEm = smokePs.emission;
        smEm.rateOverTime = attachTo != null ? 14f : 11f;
        smEm.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(attachTo != null ? 4 : 8)) });

        ParticleSystem.ShapeModule smShape = smokePs.shape;
        smShape.shapeType = ParticleSystemShapeType.Sphere;
        smShape.radius = 0.35f * clampedScale;

        ParticleSystem.SizeOverLifetimeModule smSol = smokePs.sizeOverLifetime;
        smSol.enabled = true;
        smSol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.60f, 1f, 2.45f));

        ParticleSystem.RotationOverLifetimeModule smRol = smokePs.rotationOverLifetime;
        smRol.enabled = true;
        smRol.z = new ParticleSystem.MinMaxCurve(-0.85f, 0.85f);

        ParticleSystem.ColorOverLifetimeModule smCol = smokePs.colorOverLifetime;
        smCol.enabled = true;
        Gradient smGrad = new Gradient();
        smGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.16f, 0.15f, 0.14f), 0.0f),
                new GradientColorKey(new Color(0.22f, 0.22f, 0.23f), 0.45f),
                new GradientColorKey(new Color(0.32f, 0.32f, 0.34f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.72f, 0.16f),
                new GradientAlphaKey(0.42f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        smCol.color = smGrad;

        ParticleSystemRenderer smPsr = smokeGo.GetComponent<ParticleSystemRenderer>();
        smPsr.sharedMaterial = GetVolumetricSmokeMaterial(dark: true);
        smPsr.shadowCastingMode = ShadowCastingMode.Off;
        smPsr.receiveShadows = false;

        // 2. Yorqin tirik alanga tillari (URP Additive, yumshoq hajmli olov + uchqunlar):
        GameObject flameGo = new GameObject("BlastVolumetricFlames");
        flameGo.transform.SetParent(root.transform, false);
        flameGo.transform.localPosition = Vector3.zero;
        ParticleSystem flamePs = flameGo.AddComponent<ParticleSystem>();
        flamePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule flMain = flamePs.main;
        flMain.loop = true;
        flMain.playOnAwake = false;
        flMain.duration = 1.5f;
        flMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
        flMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f * clampedScale, 3.4f * clampedScale);
        flMain.startSize = new ParticleSystem.MinMaxCurve(0.65f * clampedScale, 1.35f * clampedScale);
        flMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        flMain.gravityModifier = -0.45f;
        flMain.maxParticles = 24;
        flMain.simulationSpace = ParticleSystemSimulationSpace.World;
        flMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.86f, 0.36f, 0.92f),
            new Color(1.0f, 0.46f, 0.10f, 0.88f));

        ParticleSystem.EmissionModule flEm = flamePs.emission;
        flEm.rateOverTime = attachTo != null ? 18f : 22f;
        flEm.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(attachTo != null ? 5 : 10)) });

        ParticleSystem.ShapeModule flShape = flamePs.shape;
        flShape.shapeType = ParticleSystemShapeType.Cone;
        flShape.angle = 26f;
        flShape.radius = 0.28f * clampedScale;
        flShape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule flSol = flamePs.sizeOverLifetime;
        flSol.enabled = true;
        flSol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f),
            new Keyframe(0.28f, 1.15f),
            new Keyframe(1f, 0.15f)));

        ParticleSystem.RotationOverLifetimeModule flRol = flamePs.rotationOverLifetime;
        flRol.enabled = true;
        flRol.z = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);

        ParticleSystem.ColorOverLifetimeModule flCol = flamePs.colorOverLifetime;
        flCol.enabled = true;
        Gradient flGrad = new Gradient();
        flGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.96f, 0.68f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.56f, 0.12f), 0.38f),
                new GradientColorKey(new Color(0.85f, 0.18f, 0.03f), 0.78f),
                new GradientColorKey(new Color(0.25f, 0.06f, 0.02f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.95f, 0.15f),
                new GradientAlphaKey(0.62f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        flCol.color = flGrad;

        ParticleSystemRenderer flPsr = flameGo.GetComponent<ParticleSystemRenderer>();
        flPsr.sharedMaterial = GetVolumetricFlameMaterial();
        flPsr.shadowCastingMode = ShadowCastingMode.Off;
        flPsr.receiveShadows = false;

        ParticleSystem[] systems = { smokePs, flamePs };
        ReplaySystems(systems);

        Light fireLight = null;
        if (attachTo == null)
        {
            GameObject lightGo = new GameObject("BlastFireGlow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.65f;
            fireLight = lightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1.0f, 0.48f, 0.10f);
            fireLight.range = 10.5f * Mathf.Clamp(clampedScale, 0.7f, 1.6f);
            fireLight.intensity = 8.5f * Mathf.Clamp(clampedScale, 0.7f, 1.5f);
            fireLight.shadows = LightShadows.None;
        }

        TimedFireDecay decay = root.AddComponent<TimedFireDecay>();
        decay.Init(systems, fireLight, burnSeconds, 2.2f);
        return root;
    }

    public static GameObject SpawnVolumetricSmokeGrenadeCloud(Vector3 worldPos, float radius, float duration)
    {
        Vector3 basePos = worldPos;
        if (Physics.Raycast(worldPos + Vector3.up * 0.5f, Vector3.down, out RaycastHit gHit, 3.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            basePos = gHit.point + Vector3.up * 0.12f;
        }

        GameObject root = new GameObject("VolumetricSmokeGrenadeCloud");
        root.transform.position = basePos;

        // 1. Zich, silliq kengayuvchi markaziy tutun pardasi (CS2 / CoD uslubida):
        GameObject coreGo = new GameObject("SmokeCore");
        coreGo.transform.SetParent(root.transform, false);
        ParticleSystem corePs = coreGo.AddComponent<ParticleSystem>();
        corePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule cMain = corePs.main;
        cMain.loop = true;
        cMain.playOnAwake = false;
        cMain.duration = 4.0f;
        cMain.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.2f);
        cMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        cMain.startSize = new ParticleSystem.MinMaxCurve(2.4f, 3.9f);
        cMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        cMain.gravityModifier = -0.025f;
        cMain.maxParticles = 58;
        cMain.simulationSpace = ParticleSystemSimulationSpace.World;
        cMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.76f, 0.78f, 0.81f, 0.78f),
            new Color(0.62f, 0.65f, 0.69f, 0.68f));

        ParticleSystem.EmissionModule cEm = corePs.emission;
        cEm.rateOverTime = 12f;
        cEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 18), new ParticleSystem.Burst(0.28f, 12) });

        ParticleSystem.ShapeModule cShape = corePs.shape;
        cShape.shapeType = ParticleSystemShapeType.Hemisphere;
        cShape.radius = Mathf.Clamp(radius * 0.34f, 1.4f, 3.2f);
        cShape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.LimitVelocityOverLifetimeModule cLimit = corePs.limitVelocityOverLifetime;
        cLimit.enabled = true;
        cLimit.limit = 0.55f;
        cLimit.dampen = 0.42f;

        ParticleSystem.SizeOverLifetimeModule cSol = corePs.sizeOverLifetime;
        cSol.enabled = true;
        cSol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f),
            new Keyframe(0.24f, 1.38f),
            new Keyframe(0.82f, 1.72f),
            new Keyframe(1f, 1.95f)));

        ParticleSystem.RotationOverLifetimeModule cRol = corePs.rotationOverLifetime;
        cRol.enabled = true;
        cRol.z = new ParticleSystem.MinMaxCurve(-0.42f, 0.42f);

        ParticleSystem.ColorOverLifetimeModule cCol = corePs.colorOverLifetime;
        cCol.enabled = true;
        Gradient cGrad = new Gradient();
        cGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.84f, 0.86f, 0.89f), 0.0f),
                new GradientColorKey(new Color(0.72f, 0.75f, 0.79f), 0.55f),
                new GradientColorKey(new Color(0.62f, 0.65f, 0.70f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.82f, 0.14f),
                new GradientAlphaKey(0.74f, 0.68f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        cCol.color = cGrad;

        ParticleSystemRenderer cPsr = coreGo.GetComponent<ParticleSystemRenderer>();
        cPsr.sharedMaterial = GetVolumetricSmokeMaterial(dark: false);
        cPsr.shadowCastingMode = ShadowCastingMode.Off;
        cPsr.receiveShadows = false;

        // 2. Yuqoriga ko'tariluvchi yumshoq tutun bulutlari (tabiiy hajm uchun):
        GameObject wispGo = new GameObject("SmokeUpperWisps");
        wispGo.transform.SetParent(root.transform, false);
        wispGo.transform.localPosition = Vector3.up * 1.1f;
        ParticleSystem wispPs = wispGo.AddComponent<ParticleSystem>();
        wispPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule wMain = wispPs.main;
        wMain.loop = true;
        wMain.playOnAwake = false;
        wMain.duration = 4.0f;
        wMain.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.2f);
        wMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        wMain.startSize = new ParticleSystem.MinMaxCurve(2.8f, 4.6f);
        wMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        wMain.gravityModifier = -0.055f;
        wMain.maxParticles = 24;
        wMain.simulationSpace = ParticleSystemSimulationSpace.World;
        wMain.startColor = new Color(0.82f, 0.84f, 0.87f, 0.36f);

        ParticleSystem.EmissionModule wEm = wispPs.emission;
        wEm.rateOverTime = 5.5f;

        ParticleSystem.ShapeModule wShape = wispPs.shape;
        wShape.shapeType = ParticleSystemShapeType.Circle;
        wShape.radius = Mathf.Clamp(radius * 0.42f, 1.8f, 3.6f);
        wShape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule wSol = wispPs.sizeOverLifetime;
        wSol.enabled = true;
        wSol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.70f, 1f, 1.85f));

        ParticleSystem.RotationOverLifetimeModule wRol = wispPs.rotationOverLifetime;
        wRol.enabled = true;
        wRol.z = new ParticleSystem.MinMaxCurve(-0.30f, 0.30f);

        ParticleSystem.ColorOverLifetimeModule wCol = wispPs.colorOverLifetime;
        wCol.enabled = true;
        Gradient wGrad = new Gradient();
        wGrad.SetKeys(
            new[] { new GradientColorKey(new Color(0.86f, 0.88f, 0.90f), 0f), new GradientColorKey(new Color(0.74f, 0.76f, 0.80f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.42f, 0.22f), new GradientAlphaKey(0f, 1f) });
        wCol.color = wGrad;

        ParticleSystemRenderer wPsr = wispGo.GetComponent<ParticleSystemRenderer>();
        wPsr.sharedMaterial = GetVolumetricSmokeMaterial(dark: false);
        wPsr.shadowCastingMode = ShadowCastingMode.Off;
        wPsr.receiveShadows = false;

        ParticleSystem[] systems = { corePs, wispPs };
        ReplaySystems(systems);

        TimedFireDecay decay = root.AddComponent<TimedFireDecay>();
        decay.Init(systems, null, Mathf.Max(2f, duration - 4.2f), 5.8f);
        return root;
    }

    public static void SpawnFlashbangBurst(Vector3 worldPos)
    {
        ExplosionLightFade.Spawn(worldPos, new Color(1.0f, 0.98f, 0.92f), 34f, 24f, 0.34f);
        GameObject go = new GameObject("FlashbangVolumetricBurst");
        go.transform.position = worldPos;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule m = ps.main;
        m.loop = false;
        m.playOnAwake = false;
        m.duration = 0.28f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 3.2f);
        m.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
        m.maxParticles = 10;
        m.startColor = new Color(1.0f, 0.99f, 0.94f, 0.95f);

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.95f, 0.97f, 1f), 1f) },
            new[] { new GradientAlphaKey(0.98f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = GetVolumetricFlameMaterial();
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        ps.Play();
        Object.Destroy(go, 0.55f);
    }

    public static Material GetVolumetricSmokeMaterial(bool dark)
    {
        if (dark)
        {
            if (cachedVolumetricDarkSmokeMat == null)
            {
                cachedVolumetricDarkSmokeMat = CreateSoftParticleMaterial(new Color(0.72f, 0.72f, 0.74f, 0.92f), additive: false);
            }
            return cachedVolumetricDarkSmokeMat;
        }
        if (cachedVolumetricLightSmokeMat == null)
        {
            cachedVolumetricLightSmokeMat = CreateSoftParticleMaterial(new Color(0.92f, 0.94f, 0.96f, 0.94f), additive: false);
        }
        return cachedVolumetricLightSmokeMat;
    }

    public static Material GetVolumetricFlameMaterial()
    {
        if (cachedVolumetricFlameMat == null)
        {
            cachedVolumetricFlameMat = CreateSoftParticleMaterial(new Color(1.0f, 0.88f, 0.65f, 0.96f), additive: true);
        }
        return cachedVolumetricFlameMat;
    }

    public static GameObject InstantiateRealHydraRocket(Transform parent, float targetLength = 1.45f)
    {
        GameObject prefab = LoadPrefab(ref hydraRocketPrefab, "Projectiles/H70_Rocket_FX");
        if (prefab == null) return null;

        // H70_with_extracted_fins_and_ParticleFX prefab o'zi burun (+Z) oldinga qaragan holatda yasalgan!
        GameObject inst = Object.Instantiate(prefab, parent, false);
        inst.name = "H70_RealRocketInstance";
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one * Mathf.Clamp(targetLength / 1.40f, 0.5f, 2.0f);

        PrepareVfxInstance(inst, removeAllLights: true, forceOneShot: false, disableMonoBehaviours: true);

        MeshRenderer[] meshRends = inst.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < meshRends.Length; i++)
        {
            if (meshRends[i] != null) meshRends[i].shadowCastingMode = ShadowCastingMode.Off;
        }

        ReplaySystems(inst.GetComponentsInChildren<ParticleSystem>(true));
        return inst;
    }

    public static GameObject SpawnAmbientFire(Transform parent, Vector3 worldPos, float scale = 1.0f)
    {
        return SpawnAmbientLoopVfx(
            ref ambientFirePrefab,
            "VFX/WFX_CityFireSmoke",
            "CityAmbientFireSmoke",
            parent,
            worldPos,
            scale,
            maxParticlesCap: 12);
    }

    public static GameObject SpawnAmbientSmokePlume(Transform parent, Vector3 worldPos, float scale = 6.5f)
    {
        return SpawnAmbientLoopVfx(
            ref ambientSmokePlumePrefab,
            "VFX/WFX_CityPlumeSmoke",
            "CityAmbientSmokePlume",
            parent,
            worldPos,
            scale,
            maxParticlesCap: 12);
    }

    private static GameObject SpawnAmbientLoopVfx(
        ref GameObject cache,
        string resourcePath,
        string instanceName,
        Transform parent,
        Vector3 worldPos,
        float scale,
        int maxParticlesCap)
    {
        GameObject prefab = LoadPrefab(ref cache, resourcePath);
        if (prefab == null) return null;

        GameObject go = Object.Instantiate(prefab, parent, false);
        go.name = instanceName;
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * Mathf.Max(0.1f, scale);

        PrepareVfxInstance(go, removeAllLights: true, forceOneShot: false, disableMonoBehaviours: true);

        ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            if (ps == null) continue;
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = Mathf.Min(main.maxParticles, maxParticlesCap);
        }
        ReplaySystems(systems);
        return go;
    }

    private static void ReplaySlot(ref PooledVfxSlot slot)
    {
        if (slot.Go == null) return;
        if (!slot.Go.activeSelf) slot.Go.SetActive(true);
        ReplaySystems(slot.Systems);
    }

    private static void ReplaySystems(ParticleSystem[] systems)
    {
        if (systems == null) return;
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            if (ps == null) continue;
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(false);
        }
    }

    private static GameObject LoadPrefab(ref GameObject cache, string resourcePath)
    {
        if (cache == null)
        {
            cache = Resources.Load<GameObject>(resourcePath);
        }
        return cache;
    }

    private static void PrepareVfxInstance(GameObject root, bool removeAllLights, bool forceOneShot, bool disableMonoBehaviours)
    {
        if (root == null) return;

        StripNonVisualComponents(root, removeAllLights, disableMonoBehaviours);
        ValidateParticleShadersOnly(root);

        ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            if (ps == null) continue;

            // Zarrachalarda fizik collision qotishlarini o'chiramiz va iyerarxiya masshtabini yoqamiz:
            ParticleSystem.CollisionModule col = ps.collision;
            col.enabled = false;

            ParticleSystem.MainModule main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            if (forceOneShot)
            {
                main.loop = false;
            }
        }
    }

    private static void StripNonVisualComponents(GameObject root, bool disableLights, bool disableMonoBehaviours)
    {
        // WFX_LightFlicker [RequireComponent(Light)] xato bermasligi uchun avval MonoBehaviour'larni o'chiramiz va Light ni Destroy QILMAYMIZ!
        if (disableMonoBehaviours)
        {
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null) mb.enabled = false;
            }
        }
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
        {
            if (c != null) Object.Destroy(c);
        }
        foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
        {
            if (c != null) { c.enabled = false; Object.Destroy(c); }
        }
        foreach (AudioListener a in root.GetComponentsInChildren<AudioListener>(true))
        {
            if (a != null) { a.enabled = false; Object.Destroy(a); }
        }
        foreach (Light l in root.GetComponentsInChildren<Light>(true))
        {
            if (l == null) continue;
            l.shadows = LightShadows.None;
            if (disableLights)
            {
                l.intensity = 0f;
                l.enabled = false;
            }
            else
            {
                l.range = Mathf.Min(l.range, 14f);
            }
        }
    }

    /// <summary>
    /// WFX/Additive Alpha8 kabi ishlayotgan WarFX shaderlarini saqlab qoladi (to'rtburchak bo'lib qolmasligi uchun!),
    /// faqat shader umuman yaroqsiz bo'lsagina URP zaxirasiga o'tkazadi.
    /// </summary>
    private static void ValidateParticleShadersOnly(GameObject root)
    {
        if (root == null) return;
        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;

            if (r is ParticleSystemRenderer)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;

                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;
                    Shader sh = src.shader;
                    string srcNameLow = src.name.ToLowerInvariant();
                    string shNameLow = sh != null ? sh.name.ToLowerInvariant() : string.Empty;
                    bool isSmokeOrMult = srcNameLow.Contains("smoke") || shNameLow.Contains("multiply") || srcNameLow.Contains("mult");
                    bool isBrokenOrLegacyBuiltin = sh == null || !sh.isSupported ||
                        sh.name == "Hidden/InternalErrorShader" ||
                        sh.name.StartsWith("Particles/", System.StringComparison.Ordinal) ||
                        sh.name.StartsWith("Legacy Shaders/", System.StringComparison.Ordinal) ||
                        sh.name.StartsWith("Mobile/Particles/", System.StringComparison.Ordinal) ||
                        isSmokeOrMult;
                    if (!isBrokenOrLegacyBuiltin)
                    {
                        continue;
                    }

                    mats[m] = isSmokeOrMult
                        ? GetVolumetricSmokeMaterial(dark: true)
                        : GetOrCreateFallbackParticleMaterial(src);
                    changed = true;
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
        }
    }

    public static Texture2D GetSoftSmokePuffTexture()
    {
        if (cachedSoftSmokeTex != null) return cachedSoftSmokeTex;

        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "VolumetricSmokeCloud256";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        // 7 ta organik bulut bo'rtmalari (haqiqiy gulkaramsimon tutun hajmi, nol to'rtburchak qirrasi):
        Vector2[] lobes =
        {
            new Vector2( 0.00f,  0.02f),
            new Vector2(-0.22f,  0.14f),
            new Vector2( 0.24f,  0.10f),
            new Vector2(-0.18f, -0.18f),
            new Vector2( 0.20f, -0.16f),
            new Vector2( 0.02f,  0.26f),
            new Vector2(-0.04f, -0.25f)
        };
        float[] lobeRad = { 0.56f, 0.42f, 0.40f, 0.39f, 0.38f, 0.35f, 0.36f };

        Color[] pixels = new Color[size * size];
        float invHalf = 1f / ((size - 1) * 0.5f);
        for (int y = 0; y < size; y++)
        {
            float ny = (y - (size - 1) * 0.5f) * invHalf;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - (size - 1) * 0.5f) * invHalf;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r >= 0.96f)
                {
                    pixels[y * size + x] = new Color(1f, 1f, 1f, 0f);
                    continue;
                }

                float density = 0f;
                for (int k = 0; k < lobes.Length; k++)
                {
                    float dx = nx - lobes[k].x;
                    float dy = ny - lobes[k].y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / lobeRad[k];
                    if (d < 1f)
                    {
                        float f = 1f - d * d;
                        density += f * f * 0.42f;
                    }
                }

                // Multi-oktava organik tutun teksturasining to'lqinlari:
                float n1 = Mathf.PerlinNoise((nx + 1.5f) * 2.6f, (ny + 1.5f) * 2.6f);
                float n2 = Mathf.PerlinNoise((nx + 4.1f) * 5.8f, (ny + 3.7f) * 5.8f);
                float n3 = Mathf.PerlinNoise((nx + 8.3f) * 11.5f, (ny + 7.2f) * 11.5f);
                float fbm = n1 * 0.55f + n2 * 0.30f + n3 * 0.15f;

                float radialMask = Mathf.Clamp01((0.92f - r) / 0.34f);
                radialMask = radialMask * radialMask * (3f - 2f * radialMask);

                float alpha = Mathf.Clamp01(density * (0.68f + 0.58f * fbm) * radialMask);
                // 3D yuqoridan tushgan yorug'lik soyasi (tepa yorqinroq, past sal quyuqroq — haqiqiy hajm!):
                float topLight = Mathf.Clamp01(0.76f + ny * 0.18f + (fbm - 0.5f) * 0.22f);
                pixels[y * size + x] = new Color(topLight, topLight, topLight, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        cachedSoftSmokeTex = tex;
        return cachedSoftSmokeTex;
    }

    public static Material CreateSoftParticleMaterial(Color tint, bool additive = false)
    {
        if (cachedUrpParticleUnlit == null)
        {
            cachedUrpParticleUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
        }

        Texture2D tex = GetSoftSmokePuffTexture();
        Material mat = new Material(cachedUrpParticleUnlit);
        mat.name = additive ? "SoftParticleAdditiveMat" : "SoftSmokeAlphaMat";
        if (tex != null)
        {
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        }
        ApplyUrpTransparentParticleState(mat, tint, additive);
        return mat;
    }

    private static void ApplyUrpTransparentParticleState(Material mat, Color tint, bool additive)
    {
        if (mat == null) return;
        mat.SetOverrideTag("RenderType", "Transparent");
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_BlendOp")) mat.SetFloat("_BlendOp", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_AlphaToMask")) mat.SetFloat("_AlphaToMask", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    private static Material GetOrCreateFallbackParticleMaterial(Material src)
    {
        if (fallbackMaterials.TryGetValue(src, out Material cached) && cached != null)
        {
            return cached;
        }

        if (cachedUrpParticleUnlit == null)
        {
            cachedUrpParticleUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
        }

        Material mat = new Material(cachedUrpParticleUnlit);
        mat.name = src.name + "_URP_Fallback";
        string lowerName = (src.name + " " + (src.shader != null ? src.shader.name : string.Empty)).ToLowerInvariant();
        bool useAdditive = lowerName.Contains("add") || lowerName.Contains("flame") || lowerName.Contains("glow") || lowerName.Contains("spark") || lowerName.Contains("fire");

        Texture tex = useAdditive && src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
        if (tex == null) tex = GetSoftSmokePuffTexture();
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
        }

        Color tint = Color.white;
        if (src.HasProperty("_TintColor")) tint = src.GetColor("_TintColor") * (useAdditive ? 2.0f : 1.15f);
        else if (src.HasProperty("_Color")) tint = src.GetColor("_Color");
        if (!useAdditive)
        {
            tint = new Color(Mathf.Clamp01(tint.r * 0.72f), Mathf.Clamp01(tint.g * 0.72f), Mathf.Clamp01(tint.b * 0.74f), Mathf.Clamp(tint.a * 1.35f, 0.60f, 0.90f));
        }

        ApplyUrpTransparentParticleState(mat, tint, useAdditive);
        fallbackMaterials[src] = mat;
        return mat;
    }
}
