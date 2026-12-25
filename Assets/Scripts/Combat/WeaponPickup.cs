using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Yerga tashlangan yoki arena bo'ylab qo'yilgan qurol pickupi ([E] bilan ko'tarish, Zero-GC).
/// Ignore Raycast (Layer 2) qatlamida turadi, shuning uchun o'q va bot ko'rish nurini to'smaydi.
/// </summary>
public class WeaponPickup : MonoBehaviour
{
    public static readonly List<WeaponPickup> AllPickups = new List<WeaponPickup>(32);
    private const int MaxTempDrops = 16;
    private static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>(12);
    private static readonly RaycastHit[] GroundHits = new RaycastHit[12];

    public WeaponId weaponId;
    public int ammoInMag;
    public int reserveAmmo = -1;
    public bool isPermanentArenaSpawn;

    public Vector3 InteractionPoint => transform.position + Vector3.up * 0.16f;

    private float despawnTimer = 120f;

    public void SetDespawnTime(float seconds)
    {
        despawnTimer = Mathf.Max(1f, seconds);
    }

    private Rigidbody cachedRb;
    private float settleTimer = 1.6f;
    private float elapsedAirTime;
    private Quaternion layFlatLocalRot = Quaternion.Euler(0f, 0f, 90f);
    private Vector3 longestLocalAxis = Vector3.forward;
    private float baseBarrelAngleDeg;
    private float fallbackYaw;
    private float flatHalfThickness = 0.055f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AllPickups.Clear();
        prefabCache.Clear();
    }

    void OnEnable()
    {
        if (!AllPickups.Contains(this))
        {
            AllPickups.Add(this);
        }
    }

    void OnDisable()
    {
        AllPickups.Remove(this);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (cachedRb != null && !cachedRb.isKinematic)
        {
            elapsedAirTime += dt;
            settleTimer -= dt;
            if (settleTimer <= 0f ||
                (elapsedAirTime >= 0.35f && cachedRb.IsSleeping()) ||
                (elapsedAirTime >= 0.45f && cachedRb.linearVelocity.sqrMagnitude < 0.015f && cachedRb.angularVelocity.sqrMagnitude < 0.08f))
            {
                SnapFlatToFloor();
                cachedRb.linearVelocity = Vector3.zero;
                cachedRb.angularVelocity = Vector3.zero;
                cachedRb.isKinematic = true;
            }
        }

        if (!isPermanentArenaSpawn)
        {
            despawnTimer -= dt;
            if (despawnTimer <= 0f)
            {
                Destroy(gameObject);
                return;
            }
        }
    }

    private void SnapFlatToFloor()
    {
        int hitCount = Physics.RaycastNonAlloc(
            transform.position + Vector3.up * 0.85f,
            Vector3.down,
            GroundHits,
            6.0f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        bool foundFloor = false;
        float bestDist = float.MaxValue;
        float bestFloorY = transform.position.y;
        Vector3 bestFloorNormal = Vector3.up;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit h = GroundHits[i];
            if (h.collider == null || h.collider.gameObject.layer == 2) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider is CharacterController || h.normal.y < 0.45f) continue;
            if (h.collider.GetComponent<BotHitbox>() != null ||
                h.collider.GetComponent<LabMonsterHitbox>() != null ||
                h.collider.GetComponent<RemotePlayerHitbox>() != null ||
                h.collider.GetComponentInParent<ArenaBotAgent>() != null ||
                h.collider.GetComponentInParent<LabMonsterAgent>() != null)
            {
                continue;
            }

            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                bestFloorY = h.point.y;
                bestFloorNormal = h.normal;
                foundFloor = true;
            }
        }

        Vector3 curBarrel = transform.TransformDirection(longestLocalAxis);
        curBarrel.y = 0f;
        float curYaw = curBarrel.sqrMagnitude > 0.001f
            ? (Mathf.Atan2(curBarrel.x, curBarrel.z) * Mathf.Rad2Deg - baseBarrelAngleDeg)
            : fallbackYaw;

        if (foundFloor)
        {
            transform.position = new Vector3(transform.position.x, bestFloorY + flatHalfThickness, transform.position.z);
            transform.rotation = Quaternion.FromToRotation(Vector3.up, bestFloorNormal) * Quaternion.Euler(0f, curYaw, 0f) * layFlatLocalRot;
        }
        else
        {
            transform.rotation = Quaternion.Euler(0f, curYaw, 0f) * layFlatLocalRot;
        }
    }

    public static WeaponPickup SpawnDrop(
        WeaponId id,
        int ammo,
        Vector3 worldPos,
        Vector3 throwVel,
        bool permanent = false,
        int reserve = -1)
    {
        WeaponSpec spec = WeaponCatalog.Get(id);
        if (spec.Category != WeaponCategory.Firearm || string.IsNullOrEmpty(spec.PrefabResourcePath))
        {
            return null;
        }

        if (!permanent)
        {
            EnforceTempDropLimit();
        }

        GameObject prefab = LoadCachedWeaponPrefab(spec.PrefabResourcePath) ?? LoadCachedWeaponPrefab("Weapons/AK74M_Weapon");
        if (prefab == null) return null;

        GameObject root = new GameObject("Pickup_" + spec.ShortName);
        root.layer = 2;
        root.transform.position = worldPos;
        root.transform.rotation = Quaternion.identity;

        GameObject visual = Instantiate(prefab, root.transform);
        visual.name = spec.ShortName + "_WorldVisual";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        SciFiWeapon sw = visual.GetComponent<SciFiWeapon>();
        if (sw != null) sw.enabled = false;
        foreach (Camera c in visual.GetComponentsInChildren<Camera>(true)) if (c != null) Destroy(c);
        foreach (Light l in visual.GetComponentsInChildren<Light>(true)) if (l != null) Destroy(l);
        foreach (AudioListener a in visual.GetComponentsInChildren<AudioListener>(true)) if (a != null) Destroy(a);
        foreach (Collider col in visual.GetComponentsInChildren<Collider>(true)) if (col != null) Destroy(col);
        foreach (Animator an in visual.GetComponentsInChildren<Animator>(true)) if (an != null) an.enabled = false;

        // Agar tasodifan qo'lli model tushib qolsa, qo'l meshini yashirish va o'lchamni tekislash:
        Renderer[] rends = visual.GetComponentsInChildren<Renderer>(true);
        Bounds b = default;
        bool hasB = false;
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            if (r.name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.name.IndexOf("mag_2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.name.IndexOf("mag2", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                r.enabled = false;
                continue;
            }
            r.shadowCastingMode = ShadowCastingMode.On;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            if (!hasB) { b = r.bounds; hasB = true; }
            else b.Encapsulate(r.bounds);
        }

        Vector3 localSize = new Vector3(0.08f, 0.22f, 0.78f);
        if (hasB && b.size.magnitude > 0.001f)
        {
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float targetLen = id == WeaponId.TacticalPistol ? 0.26f : (id == WeaponId.SniperRifle ? 1.02f : 0.82f);
            float sf = longest > 0.001f ? Mathf.Clamp(targetLen / longest, 0.002f, 4.0f) : 1.0f;
            visual.transform.localScale = Vector3.one * sf;

            Bounds sb = default;
            bool hasSB = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null || !rends[i].enabled) continue;
                if (!hasSB) { sb = rends[i].bounds; hasSB = true; }
                else sb.Encapsulate(rends[i].bounds);
            }
            if (hasSB)
            {
                visual.transform.position += (root.transform.position - sb.center);
                localSize = sb.size;
            }
        }

        float sideSign = Random.value < 0.5f ? 1f : -1f;
        float minDim;
        Quaternion layRot;
        if (localSize.x <= localSize.y && localSize.x <= localSize.z)
        {
            minDim = localSize.x;
            layRot = Quaternion.Euler(0f, 0f, sideSign * 90f);
        }
        else if (localSize.y <= localSize.x && localSize.y <= localSize.z)
        {
            minDim = localSize.y;
            layRot = Quaternion.identity;
        }
        else
        {
            minDim = localSize.z;
            layRot = Quaternion.Euler(sideSign * 90f, 0f, 0f);
        }
        float halfThick = Mathf.Clamp(minDim * 0.5f, 0.035f, 0.10f);

        Vector3 longestAxis;
        if (localSize.z >= localSize.x && localSize.z >= localSize.y) longestAxis = Vector3.forward;
        else if (localSize.x >= localSize.y) longestAxis = Vector3.right;
        else longestAxis = Vector3.up;

        Vector3 baseLongest = layRot * longestAxis;
        float baseAngle = Mathf.Atan2(baseLongest.x, baseLongest.z) * Mathf.Rad2Deg;

        Vector3 boxSize = new Vector3(
            Mathf.Clamp(localSize.x, 0.06f, 0.45f),
            Mathf.Clamp(localSize.y, 0.06f, 0.45f),
            Mathf.Clamp(localSize.z, 0.22f, 1.10f));

        SetLayerRecursive(root.transform, 2);

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.size = boxSize;
        box.center = Vector3.zero;

        float initialYaw = Random.Range(0f, 360f);
        root.transform.rotation = Quaternion.Euler(0f, initialYaw, 0f) * layRot;

        CharacterController localCc = ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.localMovement != null
            ? ArenaMatchManager.Instance.localMovement.GetComponent<CharacterController>()
            : null;
        if (localCc != null && localCc.enabled)
        {
            Physics.IgnoreCollision(box, localCc, true);
        }

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = 3.2f;
        rb.linearDamping = 1.4f;
        rb.angularDamping = 3.2f;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.linearVelocity = throwVel;
        rb.angularVelocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-1.8f, 1.8f), Random.Range(-0.8f, 0.8f));

        WeaponPickup pickup = root.AddComponent<WeaponPickup>();
        pickup.weaponId = id;
        pickup.ammoInMag = Mathf.Clamp(ammo, 0, spec.MagSize);
        pickup.reserveAmmo = reserve;
        pickup.isPermanentArenaSpawn = permanent;
        pickup.cachedRb = rb;
        pickup.layFlatLocalRot = layRot;
        pickup.longestLocalAxis = longestAxis;
        pickup.baseBarrelAngleDeg = baseAngle;
        pickup.fallbackYaw = initialYaw;
        pickup.flatHalfThickness = halfThick;

        return pickup;
    }

    private static GameObject LoadCachedWeaponPrefab(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (prefabCache.TryGetValue(path, out GameObject cached) && cached != null)
        {
            return cached;
        }
        GameObject loaded = Resources.Load<GameObject>(path);
        if (loaded != null)
        {
            prefabCache[path] = loaded;
        }
        return loaded;
    }

    private static void EnforceTempDropLimit()
    {
        int tempCount = 0;
        for (int i = 0; i < AllPickups.Count; i++)
        {
            WeaponPickup p = AllPickups[i];
            if (p != null && !p.isPermanentArenaSpawn) tempCount++;
        }

        int toRemove = tempCount - MaxTempDrops + 1;
        for (int i = 0; i < AllPickups.Count && toRemove > 0; i++)
        {
            WeaponPickup p = AllPickups[i];
            if (p != null && !p.isPermanentArenaSpawn)
            {
                Destroy(p.gameObject);
                toRemove--;
            }
        }
    }

    public static void ClearDroppedPickups()
    {
        for (int i = AllPickups.Count - 1; i >= 0; i--)
        {
            WeaponPickup p = AllPickups[i];
            if (p != null && !p.isPermanentArenaSpawn)
            {
                Destroy(p.gameObject);
            }
        }
    }

    private static void SetLayerRecursive(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        for (int i = 0; i < t.childCount; i++)
        {
            SetLayerRecursive(t.GetChild(i), layer);
        }
    }
}
