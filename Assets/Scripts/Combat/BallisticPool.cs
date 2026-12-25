using UnityEngine;

/// <summary>
/// Zero-GC Obyekt hovuzi (Object Pool):
/// - 32 ta uchuvchi 5.56mm o'q (TrailRenderer bilan)
/// - 24 ta aylanib uchuvchi mis gilza (Brass Shell Casing)
/// - 40 ta devor/nishon o'q izi (Bullet Hole Decal)
/// - 48 ta uchuvchi qon tomchilari + 36 ta pol/devor qon dog'i (Blood Splatter & Decals)
/// </summary>
public class BallisticPool : MonoBehaviour
{
    private const int BulletPoolSize = 32;
    private const int CasingPoolSize = 24;
    private const int HolePoolSize = 40;
    private const int BloodDropPoolSize = 48;
    private const int BloodDecalPoolSize = 36;
    private const int SparkPoolSize = 48;
    private const float BulletSpeed = 520f;

    private struct BulletSlot
    {
        public GameObject Obj;
        public Transform Tr;
        public Renderer Rend;
        public TrailRenderer Trail;
        public Vector3 Velocity;
        public Vector3 Target;
        public Vector3 HitNormal;
        public float DistRemaining;
        public float Age;
        public bool IsTracer;
        public bool HasHit;
        public bool SpawnHole;
        public bool HolePreValidated;
        public bool IsMetal;
        public int SpawnFrame;
        public bool Active;
    }

    private struct CasingSlot
    {
        public GameObject Obj;
        public Transform Tr;
        public Vector3 Vel;
        public Vector3 AngVel;
        public float FloorY;
        public float Age;
        public bool Bounced;
        public bool Active;
    }

    private struct BloodDropSlot
    {
        public GameObject Obj;
        public Transform Tr;
        public Vector3 Vel;
        public float Age;
        public float Lifetime;
        public float StartScale;
        public float EndScale;
        public bool Active;
    }

    private static BallisticPool instance;
    private static Material bulletMat;
    private static Material bulletCoreMat;
    private static Material bulletWispMat;
    private static Gradient fmjWispGradient;
    private static Gradient tracerGradient;
    private static Material casingMat;
    private static Material holeMat;
    private static Material bloodDropMat;
    private static Material bloodDecalMat;
    private static Texture2D holeTex;
    private static Texture2D bloodDropTex;
    private static Texture2D bloodDecalTex;
    private static readonly RaycastHit[] SurfaceHits = new RaycastHit[8];
    private static int bulletShotCounter;

    private BulletSlot[] bullets;
    private CasingSlot[] casings;
    private GameObject[] holes;
    private BloodDropSlot[] bloodDrops;
    private BloodDropSlot[] sparks;
    private GameObject[] bloodDecals;
    private int nextBulletIdx;
    private int nextCasingIdx;
    private int nextHoleIdx;
    private int nextBloodDropIdx;
    private int nextSparkIdx;
    private int nextBloodDecalIdx;
    private bool hasActiveBullets;
    private bool hasActiveCasings;
    private bool hasActiveBloodDrops;
    private bool hasActiveSparks;
    private Camera cachedMainCamera;
    private AudioSource casingAudioSource;
    private float nextCasingSfxTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        bulletMat = null;
        bulletCoreMat = null;
        bulletWispMat = null;
        fmjWispGradient = null;
        tracerGradient = null;
        casingMat = null;
        holeMat = null;
        bloodDropMat = null;
        bloodDecalMat = null;
        holeTex = null;
        bloodDropTex = null;
        bloodDecalTex = null;
        bulletShotCounter = 0;
    }

    public static void ClearAllDecalsIfExists()
    {
        if (instance != null) instance.ClearAllDecals();
    }

    public static void ClearHolesNear(Vector3 center, float radius)
    {
        if (instance == null || instance.holes == null) return;
        float rSq = radius * radius;
        for (int i = 0; i < instance.holes.Length; i++)
        {
            GameObject h = instance.holes[i];
            if (h != null && h.activeSelf && (h.transform.position - center).sqrMagnitude <= rSq)
            {
                h.SetActive(false);
            }
        }
    }

    public static BallisticPool GetOrCreate()
    {
        if (instance != null) return instance;

        GameObject go = new GameObject("BallisticPool");
        instance = go.AddComponent<BallisticPool>();
        return instance;
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        EnsureMaterials();
        InitializePools();
        casingAudioSource = gameObject.AddComponent<AudioSource>();
        casingAudioSource.playOnAwake = false;
        casingAudioSource.loop = false;
        casingAudioSource.spatialBlend = 0f;
        casingAudioSource.volume = 0.16f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        UpdateBullets(dt);
        UpdateCasings(dt);
        UpdateBloodDrops(dt);
        UpdateSparks(dt);
    }

    public void SpawnBullet(Vector3 start, Vector3 targetPoint, Vector3 hitNormal, bool hasHit, bool spawnHole = true, bool isMetalHit = false, bool holePreValidated = false)
    {
        if (bullets == null) return;
        ref BulletSlot slot = ref bullets[nextBulletIdx];
        nextBulletIdx = (nextBulletIdx + 1) % BulletPoolSize;

        Vector3 dir = targetPoint - start;
        float dist = dir.magnitude;
        if (dist < 0.08f)
        {
            if (hasHit && spawnHole)
            {
                SpawnBulletHole(targetPoint, hitNormal, skipSurfaceValidation: holePreValidated);
                if (!TacticalVfxBank.SpawnBulletImpact(targetPoint, hitNormal, isMetal: isMetalHit, scale: 0.72f))
                {
                    SpawnWallSparks(targetPoint, hitNormal);
                }
            }
            return;
        }
        dir /= dist;

        bool isTracer = (bulletShotCounter++ % 4 == 0) || dist >= 44f;

        slot.Tr.position = start;
        slot.Tr.rotation = Quaternion.LookRotation(dir);
        slot.Tr.localScale = isTracer
            ? new Vector3(0.011f, 0.011f, 0.11f)
            : new Vector3(0.008f, 0.008f, 0.055f);
        if (slot.Rend != null)
        {
            slot.Rend.sharedMaterial = isTracer ? bulletMat : bulletCoreMat;
        }
        if (slot.Trail != null)
        {
            slot.Trail.emitting = isTracer;
            if (isTracer)
            {
                slot.Trail.time = 0.018f;
                slot.Trail.startWidth = 0.010f;
                slot.Trail.endWidth = 0.001f;
                slot.Trail.colorGradient = tracerGradient;
            }
            slot.Trail.Clear();
        }
        slot.Velocity = dir * BulletSpeed;
        slot.Target = targetPoint;
        slot.HitNormal = hitNormal;
        slot.DistRemaining = dist;
        slot.Age = 0f;
        slot.IsTracer = isTracer;
        slot.HasHit = hasHit;
        slot.SpawnHole = spawnHole;
        slot.HolePreValidated = holePreValidated;
        slot.IsMetal = isMetalHit;
        slot.SpawnFrame = Time.frameCount;
        slot.Active = true;
        hasActiveBullets = true;
        if (!slot.Obj.activeSelf) slot.Obj.SetActive(true);
    }

    public void EjectCasing(Vector3 origin, Quaternion weaponRot)
    {
        ref CasingSlot slot = ref casings[nextCasingIdx];
        nextCasingIdx = (nextCasingIdx + 1) % CasingPoolSize;

        slot.Tr.position = origin;
        slot.Tr.rotation = weaponRot * Quaternion.Euler(0f, 0f, 90f);
        slot.Vel = weaponRot * new Vector3(
            Random.Range(1.8f, 2.7f),
            Random.Range(1.2f, 1.9f),
            Random.Range(-0.5f, 0.3f));
        slot.AngVel = new Vector3(
            Random.Range(420f, 760f),
            Random.Range(320f, 640f),
            Random.Range(240f, 520f));
        slot.FloorY = Physics.Raycast(origin, Vector3.down, out RaycastHit floorHit, 4.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? floorHit.point.y + 0.012f
            : origin.y - 1.45f;
        slot.Age = 0f;
        slot.Bounced = false;
        slot.Active = true;
        hasActiveCasings = true;
        if (!slot.Obj.activeSelf) slot.Obj.SetActive(true);
    }

    public void SpawnBulletHole(Vector3 hitPoint, Vector3 hitNormal, bool skipSurfaceValidation = false)
    {
        if (holes == null || holes.Length == 0 || hitNormal.sqrMagnitude < 0.01f) return;

        // Faqat qo'zg'almas beton/devor/pol yuzalariga o'q teshigi qo'yamiz (mashina, eshik va bochkada havoda qolmasligi uchun):
        Vector3 n = hitNormal.normalized;
        if (!skipSurfaceValidation)
        {
            int hitCount = Physics.RaycastNonAlloc(hitPoint + n * 0.14f, -n, SurfaceHits, 0.28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool validStaticSurface = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider c = SurfaceHits[i].collider;
                if (c == null || c.isTrigger || c.gameObject.layer == 2 || c is CharacterController) continue;
                if (c.attachedRigidbody != null ||
                    c.GetComponentInParent<PlayerMovement>() != null ||
                    c.GetComponentInParent<EscapeCarController>() != null ||
                    c.GetComponentInParent<FlyableHelicopterController>() != null ||
                    c.GetComponentInParent<EnemyAttackHelicopter>() != null ||
                    c.GetComponentInParent<FlyingCombatDrone>() != null ||
                    c.GetComponentInParent<DroneRealPartDebris>() != null ||
                    c.GetComponentInParent<AutomatedSentryTurret>() != null ||
                    c.GetComponentInParent<HomingSamMissile>() != null ||
                    c.GetComponentInParent<HostileAirRocket>() != null ||
                    c.GetComponentInParent<TacticalDoor>() != null ||
                    c.GetComponentInParent<ExplosiveFuelBarrel>() != null ||
                    c.GetComponentInParent<ArenaBotAgent>() != null ||
                    c.GetComponentInParent<LabMonsterAgent>() != null ||
                    c.GetComponentInParent<AlliedSquadMember>() != null ||
                    c.GetComponentInParent<BreakableLabGlass>() != null ||
                    c.GetComponentInParent<WeaponPickup>() != null)
                {
                    return;
                }
                validStaticSurface = true;
                break;
            }
            if (!validStaticSurface) return;
        }

        GameObject hole = holes[nextHoleIdx];
        nextHoleIdx = (nextHoleIdx + 1) % HolePoolSize;
        if (hole == null) return;

        hole.transform.position = hitPoint + n * 0.012f;
        hole.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        float sz = Random.Range(0.085f, 0.135f);
        hole.transform.localScale = new Vector3(sz, sz, 1f);
        hole.SetActive(true);
    }

    public void SpawnBloodImpact(Vector3 hitPoint, Vector3 hitNormal, bool isHeavy = false, bool spawnDecals = true)
    {
        Vector3 sprayDir = hitNormal.sqrMagnitude > 0.001f ? hitNormal.normalized : Vector3.up;
        int dropCount = isHeavy ? 18 : 10;

        for (int i = 0; i < dropCount; i++)
        {
            ref BloodDropSlot slot = ref bloodDrops[nextBloodDropIdx];
            nextBloodDropIdx = (nextBloodDropIdx + 1) % BloodDropPoolSize;

            Vector3 jitter = new Vector3(
                Random.Range(-0.75f, 0.75f),
                Random.Range(-0.20f, 0.90f),
                Random.Range(-0.75f, 0.75f));
            Vector3 velDir = (sprayDir * Random.Range(0.7f, 1.5f) + jitter).normalized;
            float speed = isHeavy ? Random.Range(2.4f, 6.2f) : Random.Range(1.8f, 4.6f);

            slot.Tr.position = hitPoint + sprayDir * 0.03f;
            slot.Vel = velDir * speed + Vector3.up * Random.Range(0.5f, 1.9f);
            slot.Age = 0f;
            slot.Lifetime = Random.Range(0.24f, 0.46f);
            slot.StartScale = isHeavy ? Random.Range(0.08f, 0.14f) : Random.Range(0.06f, 0.11f);
            slot.EndScale = slot.StartScale * Random.Range(1.7f, 2.6f);
            slot.Tr.localScale = Vector3.one * slot.StartScale;
            slot.Active = true;
            hasActiveBloodDrops = true;
            slot.Obj.SetActive(true);
        }

        if (!spawnDecals) return;

        // Orqadagi devor yoki qutiga qon sachratish:
        Vector3 backDir = (-sprayDir).sqrMagnitude > 0.001f ? -sprayDir : Vector3.forward;
        if (TryFindEnvironmentHit(hitPoint + backDir * 0.15f, backDir, 3.2f, out RaycastHit wallHit))
        {
            SpawnBloodDecal(wallHit.point, wallHit.normal, isHeavy ? Random.Range(0.55f, 0.85f) : Random.Range(0.36f, 0.56f));
        }

        // Polga tushgan qon dog'i:
        if (TryFindEnvironmentHit(hitPoint + Vector3.up * 0.1f, Vector3.down, 3.0f, out RaycastHit floorHit))
        {
            Vector3 lateral = new Vector3(Random.Range(-0.32f, 0.32f), 0f, Random.Range(-0.32f, 0.32f));
            SpawnBloodDecal(floorHit.point + lateral, floorHit.normal, isHeavy ? Random.Range(0.55f, 0.82f) : Random.Range(0.38f, 0.62f));
        }
    }

    public void SpawnFloorBloodPool(Vector3 worldPos, float size = 0.78f)
    {
        if (TryFindEnvironmentHit(worldPos + Vector3.up * 0.6f, Vector3.down, 3.0f, out RaycastHit floorHit))
        {
            SpawnBloodDecal(floorHit.point, floorHit.normal, size);
        }
    }

    private void SpawnBloodDecal(Vector3 point, Vector3 normal, float size)
    {
        if (bloodDecals == null) return;
        GameObject decal = bloodDecals[nextBloodDecalIdx];
        nextBloodDecalIdx = (nextBloodDecalIdx + 1) % BloodDecalPoolSize;
        if (decal == null) return;

        Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
        if (n.y < 0.75f) return;
        decal.transform.position = point + n * 0.012f;
        decal.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        decal.transform.localScale = new Vector3(size, size, size);
        decal.SetActive(true);
    }

    public void ClearAllDecals()
    {
        if (holes != null)
        {
            for (int i = 0; i < holes.Length; i++)
            {
                if (holes[i] != null) holes[i].SetActive(false);
            }
        }
        if (bloodDecals != null)
        {
            for (int i = 0; i < bloodDecals.Length; i++)
            {
                if (bloodDecals[i] != null) bloodDecals[i].SetActive(false);
            }
        }
        if (bullets != null)
        {
            for (int i = 0; i < bullets.Length; i++)
            {
                bullets[i].Active = false;
                if (bullets[i].Trail != null) bullets[i].Trail.Clear();
                if (bullets[i].Obj != null) bullets[i].Obj.SetActive(false);
            }
            hasActiveBullets = false;
        }
    }

    private static bool TryFindEnvironmentHit(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit bestHit)
    {
        bestHit = default;
        int count = Physics.RaycastNonAlloc(origin, dir, SurfaceHits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = SurfaceHits[i];
            if (h.collider == null) continue;
            if (h.collider is CharacterController) continue;
            if (h.collider.GetComponent<BotHitbox>() != null ||
                h.collider.GetComponent<RemotePlayerHitbox>() != null ||
                h.collider.GetComponent<LabMonsterHitbox>() != null) continue;
            if (h.collider.GetComponentInParent<TacticalDoor>() != null ||
                h.collider.GetComponentInParent<BreakableLabGlass>() != null ||
                h.collider.GetComponentInParent<LabMonsterAgent>() != null) continue;
            string colName = h.collider.name;
            if (colName.StartsWith("LaserGate", System.StringComparison.Ordinal) ||
                colName.StartsWith("BioChamber", System.StringComparison.Ordinal)) continue;

            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                bestHit = h;
                found = true;
            }
        }
        return found;
    }

    private void UpdateBullets(float dt)
    {
        if (!hasActiveBullets) return;
        if (bullets == null)
        {
            hasActiveBullets = false;
            return;
        }

        bool anyRemaining = false;
        for (int i = 0; i < BulletPoolSize; i++)
        {
            ref BulletSlot slot = ref bullets[i];
            if (!slot.Active) continue;
            if (slot.Obj == null || slot.Tr == null)
            {
                slot.Active = false;
                continue;
            }

            if (slot.SpawnFrame == Time.frameCount)
            {
                anyRemaining = true;
                continue;
            }

            slot.Age += dt;
            slot.Velocity.y -= 9.81f * dt;
            Vector3 stepVec = slot.Velocity * dt;
            float stepDist = stepVec.magnitude;

            if (stepDist >= slot.DistRemaining || slot.DistRemaining <= 0.05f || slot.Age >= 1.15f)
            {
                slot.Tr.position = slot.Target;
                slot.Active = false;
                if (slot.Trail != null) slot.Trail.Clear();
                slot.Obj.SetActive(false);
                if (slot.HasHit && slot.SpawnHole && slot.Age < 1.15f)
                {
                    SpawnBulletHole(slot.Target, slot.HitNormal, skipSurfaceValidation: slot.HolePreValidated);
                    if (!TacticalVfxBank.SpawnBulletImpact(slot.Target, slot.HitNormal, isMetal: slot.IsMetal, scale: 0.72f))
                    {
                        SpawnWallSparks(slot.Target, slot.HitNormal);
                    }
                }
            }
            else
            {
                slot.Tr.position += stepVec;
                slot.DistRemaining -= stepDist;
                if (slot.Velocity.sqrMagnitude > 0.01f)
                {
                    slot.Tr.rotation = Quaternion.LookRotation(slot.Velocity);
                }
                anyRemaining = true;
            }
        }
        hasActiveBullets = anyRemaining;
    }

    private void UpdateCasings(float dt)
    {
        if (!hasActiveCasings) return;
        if (casings == null)
        {
            hasActiveCasings = false;
            return;
        }

        bool anyRemaining = false;
        for (int i = 0; i < CasingPoolSize; i++)
        {
            ref CasingSlot slot = ref casings[i];
            if (!slot.Active) continue;
            if (slot.Obj == null || slot.Tr == null)
            {
                slot.Active = false;
                continue;
            }

            slot.Age += dt;
            if (slot.Age >= 1.5f)
            {
                slot.Active = false;
                slot.Obj.SetActive(false);
                continue;
            }

            anyRemaining = true;
            slot.Vel.y -= 14f * dt;
            Vector3 move = slot.Vel * dt;
            Vector3 pos = slot.Tr.position + move;

            if (!slot.Bounced && slot.Vel.y < 0f && pos.y <= slot.FloorY)
            {
                pos.y = slot.FloorY;
                slot.Vel.y = -slot.Vel.y * 0.35f;
                slot.Vel.x *= 0.55f;
                slot.Vel.z *= 0.55f;
                slot.AngVel *= 0.45f;
                slot.Bounced = true;
                if (casingAudioSource != null && Time.time >= nextCasingSfxTime)
                {
                    AudioClip clink = TacticalAudioBank.GetFlashlightClickClip();
                    if (clink != null)
                    {
                        nextCasingSfxTime = Time.time + 0.075f;
                        casingAudioSource.pitch = Random.Range(2.1f, 2.65f);
                        casingAudioSource.PlayOneShot(clink, 0.14f);
                    }
                }
            }

            slot.Tr.position = pos;
            slot.Tr.Rotate(slot.AngVel * dt, Space.Self);
        }
        hasActiveCasings = anyRemaining;
    }

    private void UpdateBloodDrops(float dt)
    {
        if (!hasActiveBloodDrops) return;
        if (bloodDrops == null)
        {
            hasActiveBloodDrops = false;
            return;
        }

        if (cachedMainCamera == null) cachedMainCamera = Camera.main;
        Quaternion billboardRot = cachedMainCamera != null ? cachedMainCamera.transform.rotation : Quaternion.identity;

        bool anyRemaining = false;
        for (int i = 0; i < BloodDropPoolSize; i++)
        {
            ref BloodDropSlot slot = ref bloodDrops[i];
            if (!slot.Active) continue;
            if (slot.Obj == null || slot.Tr == null)
            {
                slot.Active = false;
                continue;
            }

            slot.Age += dt;
            if (slot.Age >= slot.Lifetime)
            {
                slot.Active = false;
                slot.Obj.SetActive(false);
                continue;
            }

            anyRemaining = true;
            slot.Vel.y -= 13.5f * dt;
            slot.Tr.position += slot.Vel * dt;
            slot.Tr.rotation = billboardRot;

            float t = slot.Age / slot.Lifetime;
            float sc = Mathf.Lerp(slot.StartScale, slot.EndScale, t);
            slot.Tr.localScale = new Vector3(sc, sc, sc);
        }
        hasActiveBloodDrops = anyRemaining;
    }

    private void InitializePools()
    {
        bullets = new BulletSlot[BulletPoolSize];
        for (int i = 0; i < BulletPoolSize; i++)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = "PooledBullet";
            obj.transform.SetParent(transform, false);
            obj.transform.localScale = new Vector3(0.008f, 0.008f, 0.055f);
            RemoveCollider(obj);

            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = bulletCoreMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            TrailRenderer trail = obj.AddComponent<TrailRenderer>();
            trail.time = 0.012f;
            trail.startWidth = 0.0055f;
            trail.endWidth = 0.001f;
            trail.minVertexDistance = 0.08f;
            trail.sharedMaterial = bulletWispMat;
            trail.colorGradient = fmjWispGradient;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            obj.SetActive(false);
            bullets[i] = new BulletSlot
            {
                Obj = obj,
                Tr = obj.transform,
                Rend = r,
                Trail = trail
            };
        }

        casings = new CasingSlot[CasingPoolSize];
        for (int i = 0; i < CasingPoolSize; i++)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = "PooledCasing";
            obj.transform.SetParent(transform, false);
            obj.transform.localScale = new Vector3(0.010f, 0.018f, 0.010f);
            RemoveCollider(obj);

            Renderer r = obj.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = casingMat;

            obj.SetActive(false);
            casings[i] = new CasingSlot
            {
                Obj = obj,
                Tr = obj.transform
            };
        }

        holes = new GameObject[HolePoolSize];
        for (int i = 0; i < HolePoolSize; i++)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = "PooledBulletHole";
            obj.transform.SetParent(transform, false);
            obj.transform.localScale = new Vector3(0.055f, 0.055f, 0.055f);
            RemoveCollider(obj);

            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = holeMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            obj.SetActive(false);
            holes[i] = obj;
        }

        bloodDrops = new BloodDropSlot[BloodDropPoolSize];
        for (int i = 0; i < BloodDropPoolSize; i++)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = "PooledBloodDrop";
            obj.transform.SetParent(transform, false);
            RemoveCollider(obj);

            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = bloodDropMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            obj.SetActive(false);
            bloodDrops[i] = new BloodDropSlot
            {
                Obj = obj,
                Tr = obj.transform
            };
        }

        bloodDecals = new GameObject[BloodDecalPoolSize];
        for (int i = 0; i < BloodDecalPoolSize; i++)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = "PooledBloodDecal";
            obj.transform.SetParent(transform, false);
            RemoveCollider(obj);

            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = bloodDecalMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            obj.SetActive(false);
            bloodDecals[i] = obj;
        }

        sparks = new BloodDropSlot[SparkPoolSize];
        for (int i = 0; i < SparkPoolSize; i++)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = "PooledWallSpark";
            obj.transform.SetParent(transform, false);
            RemoveCollider(obj);

            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = bulletMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            obj.SetActive(false);
            sparks[i] = new BloodDropSlot
            {
                Obj = obj,
                Tr = obj.transform
            };
        }
    }

    private void SpawnWallSparks(Vector3 hitPoint, Vector3 hitNormal)
    {
        if (sparks == null) return;
        Vector3 n = hitNormal.sqrMagnitude > 0.001f ? hitNormal.normalized : Vector3.up;
        for (int i = 0; i < 5; i++)
        {
            ref BloodDropSlot slot = ref sparks[nextSparkIdx];
            nextSparkIdx = (nextSparkIdx + 1) % SparkPoolSize;

            Vector3 dir = (n + Random.insideUnitSphere * 0.85f).normalized;
            float spd = Random.Range(3.8f, 9.5f);
            slot.Tr.position = hitPoint + n * 0.02f;
            slot.Vel = dir * spd + Vector3.up * Random.Range(0.4f, 1.8f);
            slot.Tr.rotation = Quaternion.LookRotation(dir);
            slot.Age = 0f;
            slot.Lifetime = Random.Range(0.14f, 0.28f);
            slot.StartScale = Random.Range(0.018f, 0.032f);
            slot.EndScale = 0.003f;
            slot.Tr.localScale = new Vector3(slot.StartScale, slot.StartScale, slot.StartScale * 3.5f);
            slot.Active = true;
            hasActiveSparks = true;
            slot.Obj.SetActive(true);
        }
    }

    private void UpdateSparks(float dt)
    {
        if (!hasActiveSparks) return;
        if (sparks == null)
        {
            hasActiveSparks = false;
            return;
        }

        bool anyRemaining = false;
        for (int i = 0; i < SparkPoolSize; i++)
        {
            ref BloodDropSlot slot = ref sparks[i];
            if (!slot.Active) continue;
            if (slot.Obj == null || slot.Tr == null)
            {
                slot.Active = false;
                continue;
            }

            slot.Age += dt;
            if (slot.Age >= slot.Lifetime)
            {
                slot.Active = false;
                slot.Obj.SetActive(false);
                continue;
            }

            anyRemaining = true;
            slot.Vel.y -= 16f * dt;
            slot.Tr.position += slot.Vel * dt;
            if (slot.Vel.sqrMagnitude > 0.05f) slot.Tr.rotation = Quaternion.LookRotation(slot.Vel);
            float t = slot.Age / slot.Lifetime;
            float sc = Mathf.Lerp(slot.StartScale, slot.EndScale, t);
            slot.Tr.localScale = new Vector3(sc, sc, sc * 3.5f);
        }
        hasActiveSparks = anyRemaining;
    }

    private static void RemoveCollider(GameObject obj)
    {
        Collider col = obj.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    private static void EnsureMaterials()
    {
        if (bulletMat != null) return;

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit == null) unlit = Shader.Find("Sprites/Default");

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader == null) spriteShader = unlit;

        bulletMat = new Material(unlit);
        Color tracerColor = new Color(1.0f, 0.80f, 0.40f, 1f) * 1.45f;
        if (bulletMat.HasProperty("_BaseColor")) bulletMat.SetColor("_BaseColor", tracerColor);
        bulletMat.color = tracerColor;

        bulletCoreMat = new Material(lit);
        Color copperColor = new Color(0.74f, 0.50f, 0.24f, 1f);
        if (bulletCoreMat.HasProperty("_BaseColor")) bulletCoreMat.SetColor("_BaseColor", copperColor);
        if (bulletCoreMat.HasProperty("_Color")) bulletCoreMat.SetColor("_Color", copperColor);
        if (bulletCoreMat.HasProperty("_Metallic")) bulletCoreMat.SetFloat("_Metallic", 0.86f);
        if (bulletCoreMat.HasProperty("_Smoothness")) bulletCoreMat.SetFloat("_Smoothness", 0.64f);

        bulletWispMat = new Material(spriteShader) { color = Color.white };

        fmjWispGradient = new Gradient();
        fmjWispGradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.95f, 0.92f, 0.86f), 0f),
                new GradientColorKey(new Color(0.80f, 0.78f, 0.74f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.18f, 0f),
                new GradientAlphaKey(0.06f, 0.45f),
                new GradientAlphaKey(0.00f, 1f)
            });

        tracerGradient = new Gradient();
        tracerGradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.88f, 0.56f), 0f),
                new GradientColorKey(new Color(0.96f, 0.52f, 0.16f), 0.55f),
                new GradientColorKey(new Color(0.65f, 0.32f, 0.10f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.65f, 0f),
                new GradientAlphaKey(0.20f, 0.55f),
                new GradientAlphaKey(0.00f, 1f)
            });

        casingMat = new Material(lit);
        Color brassColor = new Color(0.86f, 0.68f, 0.25f, 1f);
        if (casingMat.HasProperty("_BaseColor")) casingMat.SetColor("_BaseColor", brassColor);
        if (casingMat.HasProperty("_Color")) casingMat.SetColor("_Color", brassColor);
        if (casingMat.HasProperty("_Metallic")) casingMat.SetFloat("_Metallic", 0.92f);
        if (casingMat.HasProperty("_Smoothness")) casingMat.SetFloat("_Smoothness", 0.72f);

        holeTex = BuildBulletHoleTexture(64);
        holeMat = new Material(spriteShader)
        {
            mainTexture = holeTex,
            color = new Color(0.92f, 0.92f, 0.94f, 0.94f)
        };

        bloodDropTex = BuildBloodTexture(64, 6, 0x7A11B3u);
        bloodDecalTex = BuildBloodTexture(128, 12, 0x3D8F19u);

        bloodDropMat = new Material(spriteShader)
        {
            mainTexture = bloodDropTex,
            color = new Color(0.61f, 0.03f, 0.03f, 0.92f)
        };

        bloodDecalMat = new Material(spriteShader)
        {
            mainTexture = bloodDecalTex,
            color = new Color(0.36f, 0.015f, 0.015f, 0.88f)
        };
    }

    private static Texture2D BuildBulletHoleTexture(int size)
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

                float spokes = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 5f + 0.8f) * Mathf.Cos(ang * 3f - 0.4f)), 2.5f);
                float jag = (Mathf.Sin(ang * 9f) * 0.05f + Mathf.Cos(ang * 13f) * 0.03f);
                float effectiveR = r + jag;

                float core = Mathf.Clamp01(1f - Mathf.SmoothStep(0.18f, 0.30f, effectiveR));
                float rim = Mathf.Clamp01(1f - Mathf.SmoothStep(0.30f, 0.62f, effectiveR)) * (1f - core);
                float crackAlpha = spokes * Mathf.Clamp01(1f - Mathf.SmoothStep(0.28f, 0.88f, r)) * 0.72f;
                float dustHalo = Mathf.Clamp01(1f - Mathf.SmoothStep(0.45f, 0.94f, r)) * 0.34f;

                float alpha = Mathf.Clamp01(core + rim * 0.85f + crackAlpha + dustHalo);
                if (r >= 0.96f) alpha = 0f;

                float shade = core * 0.06f + rim * 0.34f + crackAlpha * 0.14f + dustHalo * 0.42f;
                byte rgb = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade) * 255f);
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * size + x] = new Color32(rgb, rgb, (byte)Mathf.Min(255, rgb + 3), a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildBloodTexture(int size, int satelliteCount, uint seed)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];

        Vector2[] blobs = new Vector2[satelliteCount + 1];
        float[] radii = new float[satelliteCount + 1];
        blobs[0] = new Vector2(0.5f, 0.5f);
        radii[0] = 0.27f;

        for (int b = 1; b < blobs.Length; b++)
        {
            float ang = NextRand(ref seed) * Mathf.PI * 2f;
            float dist = 0.12f + NextRand(ref seed) * 0.28f;
            blobs[b] = new Vector2(0.5f + Mathf.Cos(ang) * dist, 0.5f + Mathf.Sin(ang) * dist);
            radii[b] = 0.05f + NextRand(ref seed) * 0.12f;
        }

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float density = 0f;

                for (int b = 0; b < blobs.Length; b++)
                {
                    float dx = u - blobs[b].x;
                    float dy = v - blobs[b].y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / radii[b];
                    if (d < 1f)
                    {
                        float falloff = 1f - d * d;
                        if (falloff > density) density = falloff;
                    }
                }

                float edgeNoise = NextRand(ref seed) * 0.16f;
                float alpha = Mathf.Clamp01((density - 0.12f + edgeNoise) * 2.2f);
                byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(95f, 215f, density));
                byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(4f, 18f, density));
                byte bl = (byte)Mathf.RoundToInt(Mathf.Lerp(4f, 16f, density));
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * size + x] = new Color32(r, g, bl, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static float NextRand(ref uint seed)
    {
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        return (seed & 0xFFFFu) / 65535f;
    }
}
