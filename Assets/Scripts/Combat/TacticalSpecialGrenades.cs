using UnityEngine;

/// <summary>
/// Taktik maxsus granatalar (Zero-GC):
/// - [V] FLASHBANG: portlashni ko'rgan o'yinchi va botlar vaqtincha ko'r bo'ladi (oq ekran + eshitiruvchi ring)
/// - [B] SMOKE: 22 soniya davom etadigan tutun parda — botlar uni ichini KO'RMAYDI (CanSeePlayer bloklanadi)
/// Tutun zonalari statik registrda saqlanadi (Domain Reload'da tozalanadi).
/// </summary>
public static class TacticalSmokeClouds
{
    private struct Cloud
    {
        public Vector3 Pos;
        public float Radius;
        public float ExpireTime;
    }

    private const int MaxClouds = 10;
    private static readonly Cloud[] clouds = new Cloud[MaxClouds];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        for (int i = 0; i < MaxClouds; i++) clouds[i].ExpireTime = 0f;
    }

    public static void AddCloud(Vector3 pos, float radius, float duration)
    {
        int slot = 0;
        float oldestExpire = float.MaxValue;
        for (int i = 0; i < MaxClouds; i++)
        {
            if (clouds[i].ExpireTime <= Time.time) { slot = i; break; }
            if (clouds[i].ExpireTime < oldestExpire)
            {
                oldestExpire = clouds[i].ExpireTime;
                slot = i;
            }
        }
        clouds[slot].Pos = pos;
        clouds[slot].Radius = radius;
        clouds[slot].ExpireTime = Time.time + duration;
    }

    public static bool IsPointInSmoke(Vector3 p)
    {
        for (int i = 0; i < MaxClouds; i++)
        {
            if (clouds[i].ExpireTime <= Time.time) continue;
            float r = clouds[i].Radius;
            if ((p - clouds[i].Pos).sqrMagnitude <= r * r) return true;
        }
        return false;
    }

    /// <summary>Kesma (a→b) birorta faol tutun sharini kesib o'tsa — true (botlar ko'rmasligi uchun).</summary>
    public static bool IsLineBlocked(Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float abLenSq = ab.sqrMagnitude;
        for (int i = 0; i < MaxClouds; i++)
        {
            if (clouds[i].ExpireTime <= Time.time) continue;
            float t = abLenSq > 0.0001f ? Mathf.Clamp01(Vector3.Dot(clouds[i].Pos - a, ab) / abLenSq) : 0f;
            Vector3 closest = a + ab * t;
            float r = clouds[i].Radius;
            if ((closest - clouds[i].Pos).sqrMagnitude <= r * r) return true;
        }
        return false;
    }
}

/// <summary>22 soniyalik sekin kengayuvchi tutun pufagi (BlastSmokePuff'ning uzoq umrli versiyasi).</summary>
public class SmokeCloudPuff : MonoBehaviour
{
    private float age;
    private float lifetime = 22f;
    private float maxScale = 6.5f;
    private Vector3 drift;

    public void Init(float lifeSeconds, float targetScale)
    {
        lifetime = lifeSeconds;
        maxScale = targetScale;
    }

    void Awake()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            Material m = r.material;
            m.color = new Color(0.56f, 0.57f, 0.60f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.40f, 0.41f, 0.44f) * 0.32f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        drift = new Vector3(Random.Range(-0.20f, 0.20f), Random.Range(0.28f, 0.55f), Random.Range(-0.20f, 0.20f));
        transform.localScale = Vector3.one * 0.7f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        float growT = Mathf.Clamp01(age / 2.6f);
        float eased = growT * growT * (3f - 2f * growT);
        float scale = Mathf.Lerp(0.7f, maxScale, eased);

        // Oxirgi 2.5 s da siqilib yo'qoladi:
        float shrinkT = Mathf.Clamp01((lifetime - age) / 2.5f);
        transform.localScale = Vector3.one * (scale * shrinkT);
        transform.position += drift * (dt * (1f - growT * 0.7f));

        if (age >= lifetime) Destroy(gameObject);
    }
}

/// <summary>Flashbang portlash chaqnashi (oq, 0.3 s).</summary>
public class FlashbangFlashFade : MonoBehaviour
{
    private float age;
    private Light flashLight;

    void Awake()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            Material m = r.material;
            m.color = new Color(1.0f, 1.0f, 0.96f, 0.95f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1.0f, 1.0f, 0.94f) * 6.0f);
        }

        flashLight = gameObject.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1.0f, 0.98f, 0.92f);
        flashLight.range = 18f;
        flashLight.intensity = 9.0f;
        flashLight.shadows = LightShadows.None;
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / 0.30f);
        float s = Mathf.Lerp(0.5f, 7.5f, t);
        transform.localScale = Vector3.one * s;
        if (flashLight != null) flashLight.intensity = Mathf.Lerp(9.0f, 0f, t);
        if (age >= 0.30f) Destroy(gameObject);
    }
}

/// <summary>[V] Flashbang granata: 1.5 s fitil, portlashda o'yinchi va botlarni ko'r qiladi.</summary>
public class FlashbangProjectile : MonoBehaviour
{
    private const float FuseDuration = 1.5f;
    private const float BlindRadius = 16f;
    private const float PlayerEffectRadius = 20f;

    private float timer;
    private bool detonated;
    private AudioClip bangClip;
    private AudioClip ringClip;
    private Light beaconLight;
    private static readonly RaycastHit[] blindHits = new RaycastHit[4];

    public void Init(AudioClip bang, AudioClip ring, Light beacon)
    {
        bangClip = bang;
        ringClip = ring;
        beaconLight = beacon;
    }

    void Update()
    {
        if (detonated) return;
        timer += Time.deltaTime;

        if (beaconLight != null)
        {
            float blinkFreq = timer > 0.9f ? 20f : 8f;
            beaconLight.intensity = Mathf.Sin(timer * blinkFreq) > 0f ? 2.8f : 0.3f;
        }

        if (timer >= FuseDuration)
        {
            Detonate();
        }
    }

    private void Detonate()
    {
        detonated = true;
        Vector3 pos = transform.position;

        if (bangClip != null)
        {
            AudioSource.PlayClipAtPoint(bangClip, pos, 1.0f);
        }
        CinematicAtmosphereController.TriggerExplosionPunch(0.45f);

        Camera cam = Camera.main;
        if (cam != null)
        {
            float camDist = Vector3.Distance(pos, cam.transform.position);
            float shake = Mathf.Clamp01(1f - camDist / 18f) * 0.7f;
            if (shake > 0.02f) PlayerCameraRig.AddCameraShake(shake);

            // O'yinchi portlash tomonga qarab turganmi va qancha yaqin:
            if (camDist < PlayerEffectRadius)
            {
                Vector3 toBlast = (pos - cam.transform.position).normalized;
                float lookDot = Vector3.Dot(cam.transform.forward, toBlast);
                float distFall = Mathf.Clamp01(1f - camDist / PlayerEffectRadius);
                float lookMul = lookDot > 0f ? Mathf.Lerp(0.55f, 1.0f, lookDot) : 0.30f;
                float blind = Mathf.Clamp01(distFall * lookMul * 1.35f);

                if (blind > 0.04f && ArenaMatchManager.Instance != null)
                {
                    ArenaMatchManager.Instance.ApplyFlashBlind(blind);
                    if (ringClip != null)
                    {
                        AudioSource.PlayClipAtPoint(ringClip, cam.transform.position, Mathf.Clamp01(blind) * 0.65f);
                    }
                }
            }
        }

        // Radiusdagi botlarni ko'r qilish (ko'zidan portlashgacha devor bo'lmasa):
        Collider[] hits = Physics.OverlapSphere(pos, BlindRadius, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null) continue;
            ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
            if (bot == null || bot.IsDead) continue;

            Vector3 eye = bot.transform.position + Vector3.up * 1.48f;
            Vector3 toPos = pos - eye;
            float len = toPos.magnitude;
            bool blocked = false;
            if (len > 0.4f)
            {
                int rc = Physics.RaycastNonAlloc(eye, toPos / len, blindHits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < rc; h++)
                {
                    if (blindHits[h].collider == null) continue;
                    if (blindHits[h].transform.IsChildOf(bot.transform)) continue;
                    blocked = true;
                    break;
                }
            }
            if (blocked) continue;

            float falloff = Mathf.Clamp01(1f - len / BlindRadius);
            bot.BlindFor(1.4f + 2.6f * falloff);
        }

        TacticalVfxBank.SpawnFlashbangBurst(pos);

        Destroy(gameObject);
    }
}

/// <summary>[B] Smoke granata: 1.5 s fitildan keyin 22 soniyalik tutun parda (botlar ko'rmasligi uchun).</summary>
public class SmokeGrenadeProjectile : MonoBehaviour
{
    private const float FuseDuration = 1.5f;
    private const float CloudRadius = 7.5f;
    private const float CloudDuration = 22f;

    private float timer;
    private bool detonated;
    private AudioClip hissClip;

    public void Init(AudioClip hiss)
    {
        hissClip = hiss;
    }

    void Update()
    {
        if (detonated) return;
        timer += Time.deltaTime;
        if (timer >= FuseDuration)
        {
            Detonate();
        }
    }

    private void Detonate()
    {
        detonated = true;
        Vector3 pos = transform.position;

        if (hissClip != null)
        {
            AudioSource.PlayClipAtPoint(hissClip, pos, 0.85f);
        }

        TacticalSmokeClouds.AddCloud(pos, CloudRadius, CloudDuration);

        // Haqiqiy hajmli, silliq kengayuvchi URP tutun pardasi (qattiq sharlarsiz!):
        TacticalVfxBank.SpawnVolumetricSmokeGrenadeCloud(pos, CloudRadius, CloudDuration);

        Destroy(gameObject);
    }
}
