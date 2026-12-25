using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dushman askarlari otadigan granata (Zero-Rigidbody, SphereCast fizika, xavf indikatori bilan).
/// </summary>
public class EnemyFragGrenade : MonoBehaviour
{
    public static readonly List<EnemyFragGrenade> ActiveGrenades = new List<EnemyFragGrenade>(4);
    public static int ActiveCount => ActiveGrenades.Count;
    private const int MaxSimultaneous = 1;

    private Vector3 velocity;
    private string throwerName;
    private float fuseTimer = 2.35f;
    private float blinkTimer;
    private Light blinkLight;
    private Renderer blinkRend;
    private AudioSource pingAudio;
    private bool exploded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveGrenades.Clear();
    }

    public static bool TryGetNearestDanger(Vector3 pos, float maxRadius, out Vector3 grenadePos, out float dist)
    {
        grenadePos = Vector3.zero;
        dist = float.MaxValue;
        bool found = false;
        float bestSq = maxRadius * maxRadius;

        for (int i = 0; i < ActiveGrenades.Count; i++)
        {
            EnemyFragGrenade g = ActiveGrenades[i];
            if (g == null || g.exploded) continue;
            Vector3 p = g.transform.position;
            float sq = (p - pos).sqrMagnitude;
            if (sq <= bestSq)
            {
                bestSq = sq;
                dist = Mathf.Sqrt(sq);
                grenadePos = p;
                found = true;
            }
        }
        return found;
    }

    public static EnemyFragGrenade Spawn(Vector3 origin, Vector3 initialVel, string thrower)
    {
        if (ActiveGrenades.Count >= MaxSimultaneous) return null;

        GameObject go = new GameObject("EnemyFragGrenade");
        go.layer = 2;
        go.transform.position = origin;
        TacticalGrenadeSystem.BuildRealisticGrenadeVisual(go.transform, out Renderer lr, isFlash: false, isSmoke: false);
        foreach (Transform ch in go.GetComponentsInChildren<Transform>(true))
        {
            if (ch != null) ch.gameObject.layer = 2;
        }
        foreach (Renderer rend in go.GetComponentsInChildren<Renderer>(true))
        {
            if (rend != null)
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.lightProbeUsage = LightProbeUsage.Off;
            }
        }

        GameObject pt = new GameObject("WarnLight");
        pt.transform.SetParent(go.transform, false);
        pt.transform.localPosition = Vector3.up * 0.12f;
        Light l = pt.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1.0f, 0.15f, 0.12f);
        l.range = 4.5f;
        l.intensity = 2.6f;
        l.shadows = LightShadows.None;

        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1.0f;
        src.minDistance = 2.0f;
        src.maxDistance = 22f;
        src.rolloffMode = AudioRolloffMode.Linear;

        EnemyFragGrenade g = go.AddComponent<EnemyFragGrenade>();
        g.velocity = initialVel;
        g.throwerName = string.IsNullOrEmpty(thrower) ? "Askar" : thrower;
        g.blinkLight = l;
        g.blinkRend = lr;
        g.pingAudio = src;
        return g;
    }

    void OnEnable()
    {
        if (!ActiveGrenades.Contains(this)) ActiveGrenades.Add(this);
    }

    void OnDisable()
    {
        ActiveGrenades.Remove(this);
    }

    void Update()
    {
        if (exploded) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && mgr.IsPaused) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        fuseTimer -= dt;
        blinkTimer += dt * (fuseTimer < 0.8f ? 14f : 7f);
        bool on = Mathf.Sin(blinkTimer) > 0f;
        if (blinkLight != null) blinkLight.enabled = on;
        if (blinkRend != null) blinkRend.enabled = on;

        velocity.y -= 17.5f * dt;
        Vector3 step = velocity * dt;
        float dist = step.magnitude;
        if (dist > 0.0005f)
        {
            Vector3 dir = step / dist;
            if (Physics.SphereCast(transform.position, 0.07f, dir, out RaycastHit hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider != null && hit.collider.gameObject.layer != 2 && !(hit.collider is CharacterController))
            {
                transform.position = hit.point + hit.normal * 0.08f;
                velocity = Vector3.Reflect(velocity, hit.normal) * 0.42f;
                if (velocity.y < 0.6f && hit.normal.y > 0.6f)
                {
                    velocity.x *= 0.65f;
                    velocity.z *= 0.65f;
                }
                if (pingAudio != null && velocity.sqrMagnitude > 1.2f)
                {
                    AudioClip impact = TacticalAudioBank.GetLandImpactClip();
                    if (impact != null)
                    {
                        pingAudio.pitch = 1.65f;
                        pingAudio.PlayOneShot(impact, 0.35f);
                    }
                }
            }
            else
            {
                transform.position += step;
            }
        }

        transform.Rotate(velocity.z * 110f * dt, 90f * dt, -velocity.x * 110f * dt, Space.Self);

        if (fuseTimer <= 0f)
        {
            Explode();
        }
    }

    private void Explode()
    {
        exploded = true;
        Vector3 pos = transform.position;

        TacticalVfxBank.SpawnGrenadeExplosion(pos, 1.35f);
        AudioClip boom = TacticalAudioBank.GetRocketExplodeClip();
        if (boom != null)
        {
            AudioSource.PlayClipAtPoint(boom, pos, 0.85f);
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && mgr.localMovement != null && !mgr.IsLocalDead)
        {
            Vector3 pChest = mgr.localMovement.transform.position + Vector3.up * 1.15f;
            float dist = Vector3.Distance(pos, pChest);
            const float radius = 6.2f;
            if (dist <= radius)
            {
                bool blocked = Physics.Linecast(pos + Vector3.up * 0.15f, pChest, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float falloff = 1f - Mathf.Clamp01(dist / radius);
                float dmg = (blocked ? 18f : 55f) * (0.25f + 0.75f * falloff);
                mgr.ApplyLocalDamageFromBot(throwerName + " [GRANATA]", dmg, false, pos);
            }
        }

        Destroy(gameObject);
    }
}
