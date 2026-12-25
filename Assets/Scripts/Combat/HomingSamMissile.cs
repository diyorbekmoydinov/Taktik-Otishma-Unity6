using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Vertolyotni yuqori tezlikda ta'qib qiluvchi "yer-havo" (SAM) boshqariladigan raketa:
/// - Haqiqiy H70_Rocket_FX 3D raketa + quyuq tutun izi bilan uchadi
/// - Vertolyot tezligidan tezroq (64-74 m/s) quvib boradi va yo'nalishini real vaqtda to'g'rilaydi
/// - Bino ortiga keskin burilsangiz binoga urilib portlashi yoki pulemyot bilan havoda urib tushirilishi mumkin
/// </summary>
public class HomingSamMissile : MonoBehaviour, IDamageable
{
    public static readonly List<HomingSamMissile> ActiveMissiles = new List<HomingSamMissile>(16);

    private static readonly RaycastHit[] RayBuf = new RaycastHit[12];
    private static Material sharedSmokeTrailMat;
    private static Gradient sharedSmokeGradient;
    private static Material fallbackBodyMat;
    private static Material fallbackFlameMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveMissiles.Clear();
        sharedSmokeTrailMat = null;
        sharedSmokeGradient = null;
        fallbackBodyMat = null;
        fallbackFlameMat = null;
    }

    public FlyableHelicopterController TargetHelicopter { get; private set; }
    public Vector3 Velocity { get; private set; }
    public bool IsActive => !exploded;

    private Transform sourceRoot;
    private string launcherName = "SAM-TUREL";
    private float damage = 26f;
    private float currentSpeed = 30f;
    private float maxSpeed = 68f;
    private float turnRateDeg = 128f;
    private float elapsed;
    private float maxLife = 11.5f;
    private float health = 24f;
    private bool exploded;
    private ThermalFlareDecoy divertedFlare;
    private Collider selfCollider;
    private Light exhaustLight;

    void OnEnable()
    {
        if (!ActiveMissiles.Contains(this)) ActiveMissiles.Add(this);
    }

    void OnDisable()
    {
        ActiveMissiles.Remove(this);
    }

    public static HomingSamMissile Spawn(
        Vector3 spawnPos,
        Vector3 launchDir,
        FlyableHelicopterController targetHeli,
        Transform ownerRoot,
        string sourceName,
        float missileDamage = 26f,
        float topSpeed = 68f,
        float turnDegPerSec = 128f)
    {
        GameObject go = new GameObject("HomingSamMissile");
        go.transform.position = spawnPos;
        Vector3 dir = launchDir.sqrMagnitude > 0.001f ? launchDir.normalized : Vector3.up;
        go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        HomingSamMissile m = go.AddComponent<HomingSamMissile>();
        m.Initialize(dir, targetHeli, ownerRoot, sourceName, missileDamage, topSpeed, turnDegPerSec);
        return m;
    }

    private void Initialize(
        Vector3 launchDir,
        FlyableHelicopterController targetHeli,
        Transform ownerRoot,
        string sourceName,
        float missileDamage,
        float topSpeed,
        float turnDegPerSec)
    {
        TargetHelicopter = targetHeli;
        sourceRoot = ownerRoot;
        launcherName = string.IsNullOrEmpty(sourceName) ? "SAM-TUREL" : sourceName;
        damage = Mathf.Max(8f, missileDamage);
        maxSpeed = Mathf.Clamp(topSpeed, 46f, 88f);
        turnRateDeg = Mathf.Clamp(turnDegPerSec, 65f, 180f);
        currentSpeed = 30f;
        Velocity = launchDir * currentSpeed;
        elapsed = 0f;
        exploded = false;

        SphereCollider sc = gameObject.AddComponent<SphereCollider>();
        sc.radius = 0.65f;
        sc.isTrigger = false;
        selfCollider = sc;

        BuildVisual();

        AudioClip launchClip = TacticalAudioBank.GetRocketLaunchClip();
        if (launchClip != null)
        {
            AudioSource.PlayClipAtPoint(launchClip, transform.position, 0.92f);
        }
    }

    private void BuildVisual()
    {
        GameObject realRocket = TacticalVfxBank.InstantiateRealHydraRocket(transform, 1.95f);
        if (realRocket == null)
        {
            Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (fallbackBodyMat == null)
            {
                fallbackBodyMat = new Material(litSh) { color = new Color(0.86f, 0.86f, 0.82f) };
                if (fallbackBodyMat.HasProperty("_Metallic")) fallbackBodyMat.SetFloat("_Metallic", 0.35f);
            }
            if (fallbackFlameMat == null)
            {
                fallbackFlameMat = new Material(litSh) { color = new Color(1.0f, 0.56f, 0.14f) };
                fallbackFlameMat.EnableKeyword("_EMISSION");
                if (fallbackFlameMat.HasProperty("_EmissionColor")) fallbackFlameMat.SetColor("_EmissionColor", new Color(1.0f, 0.42f, 0.08f) * 10f);
            }

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.20f, 0.78f, 0.20f);
            Renderer br = body.GetComponent<Renderer>();
            br.sharedMaterial = fallbackBodyMat;
            br.shadowCastingMode = ShadowCastingMode.Off;

            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(flame.GetComponent<Collider>());
            flame.transform.SetParent(transform, false);
            flame.transform.localPosition = new Vector3(0f, 0f, -0.84f);
            flame.transform.localScale = new Vector3(0.26f, 0.26f, 0.62f);
            Renderer fr = flame.GetComponent<Renderer>();
            fr.sharedMaterial = fallbackFlameMat;
            fr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Osmonda aniq ko'rinadigan quyuq oq-kulrang raketa tutun izi:
        if (sharedSmokeTrailMat == null)
        {
            Shader trSh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            sharedSmokeTrailMat = new Material(trSh) { color = Color.white };
        }
        if (sharedSmokeGradient == null)
        {
            sharedSmokeGradient = new Gradient();
            sharedSmokeGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.72f, 0.24f), 0.00f),
                    new GradientColorKey(new Color(0.95f, 0.90f, 0.84f), 0.14f),
                    new GradientColorKey(new Color(0.76f, 0.76f, 0.78f), 0.55f),
                    new GradientColorKey(new Color(0.55f, 0.55f, 0.58f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.96f, 0.00f),
                    new GradientAlphaKey(0.74f, 0.22f),
                    new GradientAlphaKey(0.36f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
        }

        GameObject trailObj = new GameObject("SamSmokeTrail");
        trailObj.transform.SetParent(transform, false);
        trailObj.transform.localPosition = new Vector3(0f, 0f, -0.95f);
        TrailRenderer tr = trailObj.AddComponent<TrailRenderer>();
        tr.time = 1.15f;
        tr.startWidth = 0.28f;
        tr.endWidth = 1.05f;
        tr.minVertexDistance = 0.45f;
        tr.numCornerVertices = 2;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.sharedMaterial = sharedSmokeTrailMat;
        tr.colorGradient = sharedSmokeGradient;

        GameObject lightGo = new GameObject("SamExhaustGlow");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0f, -1.0f);
        exhaustLight = lightGo.AddComponent<Light>();
        exhaustLight.type = LightType.Point;
        exhaustLight.color = new Color(1.0f, 0.54f, 0.14f);
        exhaustLight.range = 12f;
        exhaustLight.intensity = 6.5f;
        exhaustLight.shadows = LightShadows.None;
    }

    void Update()
    {
        if (exploded) return;

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsOverlayOpen)) return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        elapsed += dt;
        if (elapsed >= maxLife)
        {
            Detonate(transform.position, null);
            return;
        }

        // Boshlang'ich 0.28s ko'tarilish bosqichi, so'ngra tezlanib vertolyotni quvish (yoki issiqlik tuzog'iga chalg'ish!):
        currentSpeed = Mathf.MoveTowards(currentSpeed, maxSpeed, 46f * dt);
        Vector3 dir = Velocity.sqrMagnitude > 0.001f ? Velocity.normalized : transform.forward;

        // Issiqlik tuzog'i (Flares) tekshiruvi: yaqin atrofda qaynoq tuzoq bo'lsa raketa unga og'ib ketadi!
        if (divertedFlare == null && elapsed >= 0.30f && ThermalFlareDecoy.ActiveFlares.Count > 0)
        {
            Vector3 heliPos = (TargetHelicopter != null && TargetHelicopter.IsFlying) ? TargetHelicopter.GetCenterWorldPos() : transform.position;
            float bestFlareSq = 48f * 48f;
            for (int i = 0; i < ThermalFlareDecoy.ActiveFlares.Count; i++)
            {
                ThermalFlareDecoy f = ThermalFlareDecoy.ActiveFlares[i];
                if (f == null || !f.IsHot) continue;
                float dToMissileSq = (f.transform.position - transform.position).sqrMagnitude;
                float dToHeliSq = (f.transform.position - heliPos).sqrMagnitude;
                if (dToMissileSq < bestFlareSq || dToHeliSq < 42f * 42f)
                {
                    bestFlareSq = dToMissileSq;
                    divertedFlare = f;
                }
            }
        }

        if (divertedFlare != null)
        {
            if (!divertedFlare.IsHot)
            {
                Detonate(transform.position, null, interceptedMidAir: true);
                return;
            }
            Vector3 toFlare = divertedFlare.transform.position - transform.position;
            float distF = toFlare.magnitude;
            if (distF <= 3.6f)
            {
                Detonate(transform.position, null, interceptedMidAir: true);
                return;
            }
            Vector3 desiredF = toFlare / Mathf.Max(0.01f, distF);
            dir = Vector3.RotateTowards(dir, desiredF, (turnRateDeg * 1.55f) * Mathf.Deg2Rad * dt, 0f).normalized;
        }
        else
        {
            bool targetValid = TargetHelicopter != null && TargetHelicopter.IsFlying && !TargetHelicopter.IsDestroyedOrCrashing;
            if (targetValid && elapsed >= 0.24f)
            {
                Vector3 targetCenter = TargetHelicopter.GetCenterWorldPos();
                Vector3 toTarget = targetCenter - transform.position;
                float dist = toTarget.magnitude;

                // Yaqinlik detonatori (proximity fuse):
                if (dist <= 4.35f)
                {
                    Detonate(transform.position, TargetHelicopter);
                    return;
                }

                // Oldindan mo'ljal olish (lead pursuit) — tez uchayotgan vertolyotni kesib tutish uchun:
                float leadTime = Mathf.Clamp((dist / Mathf.Max(20f, currentSpeed)) * 0.42f, 0f, 0.85f);
                Vector3 aimPos = targetCenter + TargetHelicopter.CurrentVelocity * leadTime;
                Vector3 desiredDir = (aimPos - transform.position).normalized;

                // Masofa yaqinlashgan sari burilish tezligi biroz oshadi, lekin keskin manyovr bilan qochish mumkin:
                float ramp = Mathf.Clamp01((elapsed - 0.24f) / 0.55f);
                float effectiveTurn = Mathf.Lerp(turnRateDeg * 0.65f, turnRateDeg, ramp);
                dir = Vector3.RotateTowards(dir, desiredDir, effectiveTurn * Mathf.Deg2Rad * dt, 0f).normalized;
            }
            else if (!targetValid && elapsed >= 1.2f)
            {
                // Nishon yo'qolganda raketa havoda o'z-o'zini yo'q qiladi:
                maxLife = Mathf.Min(maxLife, elapsed + 0.65f);
            }
        }

        Velocity = dir * currentSpeed;
        Vector3 curPos = transform.position;
        Vector3 step = Velocity * dt;
        float stepDist = step.magnitude;

        if (stepDist > 0.005f)
        {
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            int hits = Physics.RaycastNonAlloc(curPos, dir, RayBuf, stepDist + 0.65f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            int bestIdx = -1;

            for (int i = 0; i < hits; i++)
            {
                Collider c = RayBuf[i].collider;
                if (c == null || c == selfCollider || c.gameObject.layer == 2) continue;
                if (elapsed < 0.45f && sourceRoot != null && (c.transform == sourceRoot || c.transform.IsChildOf(sourceRoot))) continue;
                if (RayBuf[i].distance < bestDist)
                {
                    bestDist = RayBuf[i].distance;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                RaycastHit hit = RayBuf[bestIdx];
                FlyableHelicopterController hitHeli = hit.collider.GetComponent<FlyableHelicopterController>()
                    ?? hit.collider.GetComponentInParent<FlyableHelicopterController>();
                Detonate(hit.point, hitHeli);
                return;
            }
        }

        Vector3 nextPos = curPos + step;
        transform.position = nextPos;

        // Harakatdan keyin yaqinlik detonatorini yana tekshiramiz:
        bool targetStillValid = divertedFlare == null && TargetHelicopter != null && TargetHelicopter.IsFlying && !TargetHelicopter.IsDestroyedOrCrashing;
        if (targetStillValid && (TargetHelicopter.GetCenterWorldPos() - nextPos).sqrMagnitude <= 4.35f * 4.35f)
        {
            Detonate(nextPos, TargetHelicopter);
            return;
        }

        if (nextPos.y <= 0.2f)
        {
            Detonate(new Vector3(nextPos.x, 0.25f, nextPos.z), null);
        }
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (exploded || amount <= 0f) return;
        health -= amount;
        if (health <= 0f)
        {
            ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, true);
            Detonate(transform.position, null, interceptedMidAir: true);
        }
    }

    public void InterceptMidAir(Vector3 hitPoint)
    {
        if (exploded) return;
        ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, true);
        Detonate(hitPoint.sqrMagnitude > 0.01f ? hitPoint : transform.position, null, interceptedMidAir: true);
    }

    private void Detonate(Vector3 pos, FlyableHelicopterController directHeli, bool interceptedMidAir = false)
    {
        if (exploded) return;
        exploded = true;

        TacticalVfxBank.SpawnRocketExplosion(pos, interceptedMidAir ? 2.65f : 2.25f);
        AudioClip blastClip = TacticalAudioBank.GetRocketExplodeClip();
        if (blastClip != null)
        {
            AudioSource.PlayClipAtPoint(blastClip, pos, 0.96f);
        }

        FlyableHelicopterController impactedHeli = interceptedMidAir ? null : directHeli;
        if (!interceptedMidAir && impactedHeli == null && TargetHelicopter != null && TargetHelicopter.IsFlying)
        {
            float distToHeli = Vector3.Distance(pos, TargetHelicopter.GetCenterWorldPos());
            if (distToHeli <= 7.5f)
            {
                impactedHeli = TargetHelicopter;
            }
        }

        if (impactedHeli != null)
        {
            float dist = Vector3.Distance(pos, impactedHeli.GetCenterWorldPos());
            float falloff = directHeli != null ? 1f : Mathf.Clamp(1f - dist / 8.5f, 0.45f, 1f);
            impactedHeli.ApplyMissileDamage(damage * falloff, pos, launcherName);
        }
        else if (FlyableHelicopterController.ActiveFlyingInstance != null)
        {
            float nearDist = Vector3.Distance(pos, FlyableHelicopterController.ActiveFlyingInstance.GetCenterWorldPos());
            if (nearDist < 36f)
            {
                PlayerCameraRig.AddCameraShake((1f - nearDist / 36f) * (interceptedMidAir ? 0.32f : 0.48f));
            }
        }

        if (exhaustLight != null) exhaustLight.enabled = false;
        if (selfCollider != null) selfCollider.enabled = false;
        Destroy(gameObject);
    }
}

/// <summary>
/// Vertolyotdan [X] tugmasi bilan tashlanadigan harbiy issiqlik tuzog'i (Countermeasure Thermal Flare):
/// yorqin olovli oq tutun izi bilan tushib, ta'qib qiluvchi SAM raketalarini o'ziga og'dirib zararsizlantiradi!
/// </summary>
public class ThermalFlareDecoy : MonoBehaviour
{
    public static readonly List<ThermalFlareDecoy> ActiveFlares = new List<ThermalFlareDecoy>(24);
    private static Material sharedFlareMat;
    private static Material sharedFlareTrailMat;
    private static Gradient sharedFlareGradient;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveFlares.Clear();
        sharedFlareMat = null;
        sharedFlareTrailMat = null;
        sharedFlareGradient = null;
    }

    public bool IsHot => life > 0.35f;

    private Vector3 velocity;
    private float life = 4.5f;

    void OnEnable()
    {
        if (!ActiveFlares.Contains(this)) ActiveFlares.Add(this);
    }

    void OnDisable()
    {
        ActiveFlares.Remove(this);
    }

    public static void Spawn(Vector3 origin, Vector3 initVel)
    {
        if (sharedFlareMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            sharedFlareMat = new Material(sh) { color = new Color(1.0f, 0.94f, 0.72f) };
            sharedFlareMat.EnableKeyword("_EMISSION");
            if (sharedFlareMat.HasProperty("_EmissionColor"))
            {
                sharedFlareMat.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.34f) * 18f);
            }
        }
        if (sharedFlareTrailMat == null)
        {
            Shader trSh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            sharedFlareTrailMat = new Material(trSh) { color = Color.white };
        }
        if (sharedFlareGradient == null)
        {
            sharedFlareGradient = new Gradient();
            sharedFlareGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.92f, 0.58f), 0.00f),
                    new GradientColorKey(new Color(0.96f, 0.94f, 0.90f), 0.22f),
                    new GradientColorKey(new Color(0.84f, 0.85f, 0.88f), 0.75f),
                    new GradientColorKey(new Color(0.72f, 0.74f, 0.78f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.00f),
                    new GradientAlphaKey(0.72f, 0.25f),
                    new GradientAlphaKey(0.32f, 0.70f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
        }

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "HeliThermalFlare";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * 0.34f;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = sharedFlareMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.time = 1.65f;
        tr.startWidth = 0.24f;
        tr.endWidth = 1.15f;
        tr.minVertexDistance = 0.35f;
        tr.numCornerVertices = 2;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.sharedMaterial = sharedFlareTrailMat;
        tr.colorGradient = sharedFlareGradient;

        ThermalFlareDecoy decoy = go.AddComponent<ThermalFlareDecoy>();
        decoy.velocity = initVel;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        life -= dt;
        if (life <= 0f || transform.position.y <= 0.2f)
        {
            Destroy(gameObject);
            return;
        }

        velocity.y -= 9.5f * dt;
        velocity *= Mathf.Max(0.2f, 1f - 0.85f * dt);
        transform.position += velocity * dt;
        float flick = 0.28f + 0.10f * Mathf.Abs(Mathf.Sin(Time.time * 32f));
        transform.localScale = Vector3.one * flick;
    }
}
