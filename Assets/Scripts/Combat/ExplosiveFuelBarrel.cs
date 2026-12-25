using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Call of Duty uslubidagi portlovchi qizil yoqilg'i bochkasi (Explosive Fuel Barrel):
/// - 1-o'q tekkanda olov purkab pishillaydi, 0.55 s dan keyin (yoki 2-o'q/granata/RPG tekkanda darhol) portlaydi!
/// - Yaqinidagi boshqa bochkalarni zanjirli portlatadi (Chain Reaction)
/// - 10 m radiusdagi dushman askarlar, mutantlar, dronlar va turellarni uchirib yo'q qiladi.
/// </summary>
public class ExplosiveFuelBarrel : MonoBehaviour, IDamageable
{
    public static readonly List<ExplosiveFuelBarrel> ActiveBarrels = new List<ExplosiveFuelBarrel>(48);
    private static readonly Collider[] BlastHits = new Collider[48];
    private static Material cachedHazardRedMat;
    private static Material cachedHazardBandMat;
    private static Material cachedIgniteFlameMat;

    public bool IsExploded { get; private set; }

    private float health = 45f;
    private bool isIgnited;
    private float igniteTimer;
    private GameObject igniteFlameObj;
    private Light igniteLight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveBarrels.Clear();
        cachedHazardRedMat = null;
        cachedHazardBandMat = null;
        cachedIgniteFlameMat = null;
    }

    void OnEnable()
    {
        if (!ActiveBarrels.Contains(this)) ActiveBarrels.Add(this);
    }

    void OnDisable()
    {
        ActiveBarrels.Remove(this);
    }

    public static ExplosiveFuelBarrel Spawn(Transform parent, string name, Vector3 worldPos, float yawDeg = 0f)
    {
        GameObject root = new GameObject(string.IsNullOrEmpty(name) ? "ExplosiveBarrel" : name);
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.position = worldPos;
        root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        EnsureSharedMaterials();

        GameObject drumPrefab = RealisticPropHelper.LoadFirstAvailable(
            "CityProps/Mint/red-oil-drum",
            "CityProps/PH/propane_tank/propane_tank_1k",
            "CityProps/PH/Barrel_02/Barrel_02_1k");

        if (drumPrefab != null)
        {
            GameObject visual = RealisticPropHelper.SpawnFittedByMaxDim(
                root.transform,
                "BarrelVisual",
                drumPrefab,
                1.12f,
                Vector3.zero,
                0f,
                worldSpace: false,
                groundBottom: true,
                alignLongestHorizontalToZ: false,
                addBoxCollider: false);

            // Qizil ogohlantiruvchi halqa (jangda darhol ko'zga tashlanishi uchun):
            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "HazardBand";
            Destroy(band.GetComponent<Collider>());
            band.transform.SetParent(root.transform, false);
            band.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            band.transform.localScale = new Vector3(0.64f, 0.045f, 0.64f);
            Renderer br = band.GetComponent<Renderer>();
            if (br != null)
            {
                br.sharedMaterial = cachedHazardBandMat;
                br.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        else
        {
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "BarrelFallback";
            Destroy(cyl.GetComponent<Collider>());
            cyl.transform.SetParent(root.transform, false);
            cyl.transform.localPosition = new Vector3(0f, 0.54f, 0f);
            cyl.transform.localScale = new Vector3(0.62f, 0.54f, 0.62f);
            Renderer cr = cyl.GetComponent<Renderer>();
            if (cr != null) cr.sharedMaterial = cachedHazardRedMat;
        }

        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.radius = 0.36f;
        col.height = 1.12f;
        col.center = new Vector3(0f, 0.56f, 0f);

        ExplosiveFuelBarrel barrel = root.AddComponent<ExplosiveFuelBarrel>();
        return barrel;
    }

    private static void EnsureSharedMaterials()
    {
        if (cachedHazardRedMat != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        cachedHazardRedMat = new Material(sh) { color = new Color(0.84f, 0.14f, 0.10f) };
        if (cachedHazardRedMat.HasProperty("_Metallic")) cachedHazardRedMat.SetFloat("_Metallic", 0.42f);
        if (cachedHazardRedMat.HasProperty("_Smoothness")) cachedHazardRedMat.SetFloat("_Smoothness", 0.38f);

        cachedHazardBandMat = new Material(sh) { color = new Color(1.0f, 0.78f, 0.10f) };
        cachedHazardBandMat.EnableKeyword("_EMISSION");
        if (cachedHazardBandMat.HasProperty("_EmissionColor"))
        {
            cachedHazardBandMat.SetColor("_EmissionColor", new Color(1.0f, 0.62f, 0.08f) * 1.4f);
        }

        cachedIgniteFlameMat = new Material(sh) { color = new Color(1.0f, 0.56f, 0.12f) };
        cachedIgniteFlameMat.EnableKeyword("_EMISSION");
        if (cachedIgniteFlameMat.HasProperty("_EmissionColor"))
        {
            cachedIgniteFlameMat.SetColor("_EmissionColor", new Color(1.0f, 0.48f, 0.06f) * 6.5f);
        }
    }

    public void TriggerChainIgnition(float delaySeconds)
    {
        if (IsExploded) return;
        if (!isIgnited)
        {
            StartIgnite(Mathf.Clamp(delaySeconds, 0.08f, 0.35f));
        }
        else if (igniteTimer > delaySeconds)
        {
            igniteTimer = Mathf.Max(0.06f, delaySeconds);
        }
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsExploded || amount <= 0f) return;

        health -= amount;
        ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, health <= 0f);

        if (health <= 0f)
        {
            Detonate();
        }
        else if (!isIgnited)
        {
            StartIgnite(0.55f);
        }
    }

    private void StartIgnite(float fuseDelay)
    {
        isIgnited = true;
        igniteTimer = fuseDelay;
        EnsureSharedMaterials();

        if (igniteFlameObj == null)
        {
            igniteFlameObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            igniteFlameObj.name = "BarrelIgniteJet";
            Destroy(igniteFlameObj.GetComponent<Collider>());
            igniteFlameObj.transform.SetParent(transform, false);
            igniteFlameObj.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            igniteFlameObj.transform.localScale = new Vector3(0.24f, 0.48f, 0.24f);
            Renderer r = igniteFlameObj.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = cachedIgniteFlameMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            igniteLight = igniteFlameObj.AddComponent<Light>();
            igniteLight.type = LightType.Point;
            igniteLight.color = new Color(1.0f, 0.52f, 0.12f);
            igniteLight.range = 8.5f;
            igniteLight.intensity = 9f;
            igniteLight.shadows = LightShadows.None;
        }
    }

    void Update()
    {
        if (!isIgnited || IsExploded) return;
        igniteTimer -= Time.deltaTime;
        if (igniteFlameObj != null)
        {
            float flicker = 0.85f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 42f));
            igniteFlameObj.transform.localScale = new Vector3(0.22f * flicker, 0.55f * flicker, 0.22f * flicker);
            if (igniteLight != null) igniteLight.intensity = 10f * flicker;
        }
        if (igniteTimer <= 0f)
        {
            Detonate();
        }
    }

    public void Detonate()
    {
        if (IsExploded) return;
        IsExploded = true;
        isIgnited = false;

        Vector3 blastPos = transform.position + Vector3.up * 0.65f;

        if (!TacticalVfxBank.SpawnRocketExplosion(blastPos, 1.95f))
        {
            TacticalVfxBank.SpawnDroneExplosion(blastPos, 2.0f);
        }
        CreatureShockwaveRing.Spawn(transform.position, new Color(1.0f, 0.44f, 0.08f), 8.2f);
        CinematicAtmosphereController.TriggerExplosionPunch(0.92f);

        AudioClip blastClip = TacticalAudioBank.GetRocketExplodeClip();
        if (blastClip != null)
        {
            AudioSource.PlayClipAtPoint(blastClip, blastPos, 1.0f);
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            float camDist = Vector3.Distance(blastPos, cam.transform.position);
            if (camDist < 34f)
            {
                float power = Mathf.Clamp01(1f - camDist / 34f);
                PlayerCameraRig.AddCameraShake(power * 1.45f);
            }
        }

        const float blastRadius = 10.2f;
        const float maxDamage = 250f;
        int hitCount = Physics.OverlapSphereNonAlloc(blastPos, blastRadius, BlastHits, ~0, QueryTriggerInteraction.Ignore);
        HashSet<object> dedup = new HashSet<object>();

        for (int i = 0; i < hitCount; i++)
        {
            Collider c = BlastHits[i];
            if (c == null || c.transform.IsChildOf(transform)) continue;

            Vector3 closest = c.ClosestPoint(blastPos);
            float dist = Vector3.Distance(blastPos, closest);
            float falloff = Mathf.Clamp(1f - dist / blastRadius, 0.25f, 1.0f);
            float dmg = maxDamage * falloff;
            Vector3 pushDir = (closest - blastPos).sqrMagnitude > 0.001f ? (closest - blastPos).normalized : Vector3.up;

            ExplosiveFuelBarrel otherBarrel = c.GetComponentInParent<ExplosiveFuelBarrel>();
            if (otherBarrel != null && otherBarrel != this && !otherBarrel.IsExploded && dedup.Add(otherBarrel))
            {
                otherBarrel.TriggerChainIgnition(0.16f + (dist / blastRadius) * 0.14f);
                continue;
            }

            ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
            if (bot != null && !bot.IsDead && dedup.Add(bot))
            {
                bot.ApplyDamage(dmg, false, closest, -pushDir, pushDir, 22f * falloff);
                continue;
            }

            LabMonsterAgent monster = c.GetComponentInParent<LabMonsterAgent>();
            if (monster != null && !monster.IsDead && dedup.Add(monster))
            {
                monster.ApplyDamage(dmg, false, closest, -pushDir);
                continue;
            }

            IDamageable idmg = c.GetComponent<IDamageable>() ?? c.GetComponentInParent<IDamageable>();
            if (idmg != null && dedup.Add(idmg))
            {
                idmg.TakeDamage(dmg, closest, -pushDir);
            }
        }

        // Agar o'yinchi portlayotgan bochkaga juda yaqin (< 5.2m) turgan bo'lsa engil portlash zarari:
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        if (pm != null)
        {
            float pDist = Vector3.Distance(blastPos, pm.transform.position + Vector3.up * 1.0f);
            if (pDist < 5.2f)
            {
                float selfDmg = Mathf.Lerp(42f, 8f, pDist / 5.2f);
                ArenaMatchManager.Instance?.ApplyLocalDamageFromBot("PORTLASH", selfDmg, false, blastPos);
            }
        }

        // Uchib sochiluvchi yonayotgan metall parchalari:
        for (int k = 0; k < 8; k++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "BarrelDebris";
            shard.transform.position = blastPos + Random.insideUnitSphere * 0.35f;
            shard.transform.localScale = new Vector3(Random.Range(0.08f, 0.22f), Random.Range(0.04f, 0.10f), Random.Range(0.12f, 0.26f));
            Destroy(shard.GetComponent<Collider>());
            shard.AddComponent<BlastDebrisChunk>();
        }

        Destroy(gameObject);
    }
}
