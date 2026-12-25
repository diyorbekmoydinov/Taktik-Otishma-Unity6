using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Havoda uchib yuruvchi jangovar Dron-Robot:
/// - Patrul qiladi va o'yinchiga qizil lazer o'q uzadi
/// - Yo'q qilinganda portlab, parraklari va korpus detallari har tomonga sochilib buzilib ketadi!
/// </summary>
public class FlyingCombatDrone : MonoBehaviour, IDamageable
{
    public static readonly List<FlyingCombatDrone> ActiveDrones = new List<FlyingCombatDrone>(16);

    private Transform playerTarget;
    private float hoverBaseY;
    private Vector3 patrolCenter;
    private float hp = 110f;
    private bool isDestroyed;
    public bool IsDestroyed => isDestroyed;
    private float fireCooldown;
    private float hoverPhase;
    private float strafeSign = 1f;
    private float strafeSwitchTimer = 2.5f;
    private Transform[] rotors;
    private float[] rotorSpinDirs;
    private Transform gunAttachBone;
    private Transform droneMuzzle;
    private GameObject muzzleFlashGo;
    private Light muzzleFlashLight;
    private float muzzleFlashTimer;
    private readonly System.Collections.Generic.List<DroneTracerFx> activeTracers = new System.Collections.Generic.List<DroneTracerFx>(8);
    private struct DroneTracerFx { public GameObject Go; public TrailRenderer Trail; public Vector3 Velocity; public float Life; }
    private readonly System.Collections.Generic.Queue<DroneTracerFx> tracerPool = new System.Collections.Generic.Queue<DroneTracerFx>(12);
    private static readonly RaycastHit[] droneRayBuf = new RaycastHit[16];
    private static Material cachedDroneTracerMat;
    private static Material cachedDroneTrailMat;
    private bool zoneStreamingCulled;
    private Renderer[] cachedDroneRenderers;
    private AudioSource spatialAudio;
    private AudioSource hoverAudio;
    private int burstShotsLeft;
    private float burstTimer;
    private Vector3 prevPos;
    private static AudioClip droneGunClip;
    private static AudioClip droneHoverClip;
    private static AudioClip droneShatterClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveDrones.Clear();
        droneGunClip = null;
        droneHoverClip = null;
        droneShatterClip = null;
        cachedDroneTracerMat = null;
        cachedDroneTrailMat = null;
    }

    void OnEnable()
    {
        if (!ActiveDrones.Contains(this)) ActiveDrones.Add(this);
    }

    void OnDisable()
    {
        ActiveDrones.Remove(this);
        ClearActiveTracersToPool();
    }

    void OnDestroy()
    {
        ActiveDrones.Remove(this);
        for (int i = activeTracers.Count - 1; i >= 0; i--)
        {
            if (activeTracers[i].Go != null) Destroy(activeTracers[i].Go);
        }
        activeTracers.Clear();
        while (tracerPool.Count > 0)
        {
            DroneTracerFx pooled = tracerPool.Dequeue();
            if (pooled.Go != null) Destroy(pooled.Go);
        }
    }

    private void ClearActiveTracersToPool()
    {
        for (int i = activeTracers.Count - 1; i >= 0; i--)
        {
            DroneTracerFx fx = activeTracers[i];
            if (fx.Go != null)
            {
                if (fx.Trail != null) fx.Trail.Clear();
                fx.Go.SetActive(false);
                if (tracerPool.Count < 12) tracerPool.Enqueue(fx);
                else Destroy(fx.Go);
            }
        }
        activeTracers.Clear();
    }

    public void Initialize(Vector3 startPos, Transform target, float maxHp = 110f)
    {
        transform.position = startPos;
        patrolCenter = startPos;
        hoverBaseY = startPos.y;
        playerTarget = target;
        hp = maxHp;
        hoverPhase = Random.Range(0f, 6.28f);
        strafeSign = Random.value < 0.5f ? 1f : -1f;
        prevPos = startPos;

        BuildVisual();

        SphereCollider hitCol = gameObject.AddComponent<SphereCollider>();
        hitCol.radius = 0.72f;
        hitCol.isTrigger = false;

        spatialAudio = gameObject.AddComponent<AudioSource>();
        spatialAudio.playOnAwake = false;
        spatialAudio.spatialBlend = 1.0f;
        spatialAudio.minDistance = 2.0f;
        spatialAudio.maxDistance = 36f;
        spatialAudio.rolloffMode = AudioRolloffMode.Logarithmic;
        spatialAudio.dopplerLevel = 0f;

        EnsureClips();

        // Haqiqiy yozib olingan kvadrokopter droni g'uvillashi (100% 3D — faqat yaqinlashganda eshitiladi!):
        hoverAudio = gameObject.AddComponent<AudioSource>();
        hoverAudio.playOnAwake = false;
        hoverAudio.priority = 44;
        hoverAudio.spatialBlend = 1.0f;
        hoverAudio.minDistance = 2.5f;
        hoverAudio.maxDistance = 22.5f;
        hoverAudio.rolloffMode = AudioRolloffMode.Linear;
        hoverAudio.dopplerLevel = 0.35f;
        hoverAudio.loop = true;
        hoverAudio.volume = 0f;
        if (droneHoverClip != null)
        {
            hoverAudio.clip = droneHoverClip;
            hoverAudio.pitch = Random.Range(0.96f, 1.05f);
        }
        cachedDroneRenderers = GetComponentsInChildren<Renderer>(true);
    }

    public void SetZoneStreamingActive(bool active)
    {
        bool shouldCull = !active;
        if (zoneStreamingCulled == shouldCull) return;
        zoneStreamingCulled = shouldCull;
        if (cachedDroneRenderers != null)
        {
            for (int i = 0; i < cachedDroneRenderers.Length; i++)
            {
                if (cachedDroneRenderers[i] != null) cachedDroneRenderers[i].enabled = active && !isDestroyed;
            }
        }
        if (hoverAudio != null && !active && hoverAudio.isPlaying)
        {
            hoverAudio.volume = 0f;
            hoverAudio.Pause();
        }
        if (!active)
        {
            ClearActiveTracersToPool();
        }
    }

    private void BuildVisual()
    {
        GameObject glbPrefab = Resources.Load<GameObject>("Drone/source/AV drone");
        if (glbPrefab != null)
        {
            GameObject inst = Instantiate(glbPrefab, transform);
            inst.name = "DroneModel";
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) if (c != null) Destroy(c);
            foreach (Camera cam in inst.GetComponentsInChildren<Camera>(true)) if (cam != null) Destroy(cam);
            foreach (Light l in inst.GetComponentsInChildren<Light>(true)) if (l != null) Destroy(l);
            foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) if (a != null) Destroy(a);

            Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool hasB = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!hasB) { b = rends[i].bounds; hasB = true; }
                else b.Encapsulate(rends[i].bounds);
            }
            if (hasB && b.size.magnitude > 0.01f)
            {
                float scale = Mathf.Clamp(1.35f / b.size.magnitude, 0.1f, 8f);
                inst.transform.localScale = Vector3.one * scale;
            }

            // Dronning O'Z modelidagi HAQIQIY parrak suyaklari (front_l, front_r, back_l, back_r) topilib aylantiriladi:
            string[] motorNames = { "front_l", "front_r", "back_l", "back_r" };
            Vector3[] fallbackOffsets =
            {
                new Vector3( 0.42f, 0.18f,  0.42f),
                new Vector3(-0.42f, 0.18f,  0.42f),
                new Vector3( 0.42f, 0.18f, -0.42f),
                new Vector3(-0.42f, 0.18f, -0.42f)
            };
            rotors = new Transform[4];
            rotorSpinDirs = new float[] { 1f, -1f, -1f, 1f };

            Material fallbackBladeMat = null;
            for (int i = 0; i < 4; i++)
            {
                Transform motor = FindDeepChild(inst.transform, motorNames[i]);
                if (motor != null)
                {
                    rotors[i] = motor;
                }
                else
                {
                    if (fallbackBladeMat == null)
                    {
                        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        fallbackBladeMat = new Material(sh) { color = new Color(0.14f, 0.16f, 0.18f) };
                    }
                    GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blade.name = "RotorBlade_" + i;
                    Destroy(blade.GetComponent<Collider>());
                    blade.GetComponent<Renderer>().sharedMaterial = fallbackBladeMat;
                    blade.transform.SetParent(transform, false);
                    blade.transform.localPosition = fallbackOffsets[i];
                    blade.transform.localScale = new Vector3(0.42f, 0.015f, 0.05f);
                    rotors[i] = blade.transform;
                }
            }

            gunAttachBone = FindDeepChild(inst.transform, "gun_attach");
            GameObject muzzleGo = new GameObject("DroneGunMuzzle");
            if (gunAttachBone != null)
            {
                muzzleGo.transform.SetParent(gunAttachBone, false);
                muzzleGo.transform.localPosition = new Vector3(0f, -0.008f, 0.16f);
            }
            else
            {
                muzzleGo.transform.SetParent(transform, false);
                muzzleGo.transform.localPosition = new Vector3(0f, -0.05f, 0.55f);
            }
            droneMuzzle = muzzleGo.transform;
            CreateDroneMuzzleFlash();
        }
        else
        {
            // Kuchli taktik kvadrokopter ko'rinishi (GLB import bo'lmagan holat uchun zaxira):
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material bodyMat = new Material(sh);
            bodyMat.color = new Color(0.18f, 0.20f, 0.24f);
            Material eyeMat = new Material(sh);
            eyeMat.color = new Color(1.0f, 0.16f, 0.12f);
            eyeMat.EnableKeyword("_EMISSION");
            eyeMat.SetColor("_EmissionColor", new Color(1.0f, 0.18f, 0.12f) * 3.0f);

            GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hull.transform.SetParent(transform, false);
            hull.transform.localScale = new Vector3(0.58f, 0.24f, 0.72f);
            Destroy(hull.GetComponent<Collider>());
            hull.GetComponent<Renderer>().sharedMaterial = bodyMat;

            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.transform.SetParent(transform, false);
            eye.transform.localPosition = new Vector3(0f, -0.02f, 0.36f);
            eye.transform.localScale = Vector3.one * 0.16f;
            Destroy(eye.GetComponent<Collider>());
            eye.GetComponent<Renderer>().sharedMaterial = eyeMat;

            rotors = new Transform[4];
            rotorSpinDirs = new float[] { 1f, -1f, -1f, 1f };
            Vector3[] armOffsets =
            {
                new Vector3(-0.48f, 0.06f, 0.44f),
                new Vector3(0.48f, 0.06f, 0.44f),
                new Vector3(-0.48f, 0.06f, -0.44f),
                new Vector3(0.48f, 0.06f, -0.44f)
            };
            for (int i = 0; i < 4; i++)
            {
                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arm.transform.SetParent(transform, false);
                arm.transform.localPosition = armOffsets[i] * 0.5f;
                arm.transform.localRotation = Quaternion.LookRotation(armOffsets[i].normalized);
                arm.transform.localScale = new Vector3(0.06f, 0.05f, 0.65f);
                Destroy(arm.GetComponent<Collider>());
                arm.GetComponent<Renderer>().sharedMaterial = bodyMat;

                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.transform.SetParent(transform, false);
                blade.transform.localPosition = armOffsets[i] + Vector3.up * 0.05f;
                blade.transform.localScale = new Vector3(0.46f, 0.015f, 0.06f);
                Destroy(blade.GetComponent<Collider>());
                blade.GetComponent<Renderer>().sharedMaterial = bodyMat;
                rotors[i] = blade.transform;
            }

            GameObject muzzleGo = new GameObject("DroneGunMuzzle");
            muzzleGo.transform.SetParent(transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, -0.08f, 0.48f);
            droneMuzzle = muzzleGo.transform;
            CreateDroneMuzzleFlash();
        }
    }

    private void CreateDroneMuzzleFlash()
    {
        if (droneMuzzle == null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material flashMat = new Material(sh) { color = new Color(1.0f, 0.78f, 0.25f) };
        flashMat.EnableKeyword("_EMISSION");
        if (flashMat.HasProperty("_EmissionColor")) flashMat.SetColor("_EmissionColor", new Color(1.0f, 0.68f, 0.16f) * 8f);

        muzzleFlashGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        muzzleFlashGo.name = "DroneMuzzleFlash";
        Destroy(muzzleFlashGo.GetComponent<Collider>());
        muzzleFlashGo.transform.SetParent(droneMuzzle, false);
        muzzleFlashGo.transform.localPosition = Vector3.zero;
        muzzleFlashGo.transform.localScale = new Vector3(0.065f, 0.065f, 0.13f);
        muzzleFlashGo.GetComponent<Renderer>().sharedMaterial = flashMat;

        muzzleFlashLight = muzzleFlashGo.AddComponent<Light>();
        muzzleFlashLight.type = LightType.Point;
        muzzleFlashLight.color = new Color(1.0f, 0.72f, 0.22f);
        muzzleFlashLight.range = 6.5f;
        muzzleFlashLight.intensity = 6f;
        muzzleFlashLight.shadows = LightShadows.None;
        muzzleFlashGo.SetActive(false);
    }

    void Update()
    {
        if (isDestroyed || zoneStreamingCulled) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Haqiqiy kvadrokopter ovozi FAQAT o'yinchi dronga yaqinlashganda (<= 23 m) chiqadi va yaqinlashgan sari kuchayadi:
        float frameSpeed = (transform.position - prevPos).magnitude / dt;
        prevPos = transform.position;
        if (hoverAudio != null && droneHoverClip != null)
        {
            float distToListener = playerTarget != null
                ? Vector3.Distance(transform.position, playerTarget.position + Vector3.up * 1.4f)
                : 999f;
            const float hearRadius = 23.0f;
            if (distToListener <= hearRadius && hoverAudio.enabled && gameObject.activeInHierarchy)
            {
                if (!hoverAudio.isPlaying)
                {
                    hoverAudio.clip = droneHoverClip;
                    hoverAudio.Play();
                }
                float proximity = 1f - Mathf.Clamp01((distToListener - 2.5f) / (hearRadius - 2.5f));
                float proxCurve = proximity * Mathf.Sqrt(proximity);
                float targetPitch = Mathf.Clamp(0.95f + frameSpeed * 0.032f + Mathf.Sin(hoverPhase * 1.15f) * 0.022f, 0.90f, 1.28f);
                hoverAudio.pitch = Mathf.Lerp(hoverAudio.pitch, targetPitch, Mathf.Clamp01(dt * 8f));
                float targetVol = proxCurve * Mathf.Clamp(0.84f + frameSpeed * 0.024f, 0.80f, 1.0f);
                hoverAudio.volume = Mathf.Lerp(hoverAudio.volume, targetVol, Mathf.Clamp01(dt * 9f));
            }
            else
            {
                hoverAudio.volume = Mathf.Lerp(hoverAudio.volume, 0f, Mathf.Clamp01(dt * 12f));
                if (hoverAudio.isPlaying && hoverAudio.volume <= 0.005f)
                {
                    hoverAudio.Pause();
                }
            }
        }

        if (rotors != null)
        {
            for (int i = 0; i < rotors.Length; i++)
            {
                if (rotors[i] != null)
                {
                    float dir = (rotorSpinDirs != null && i < rotorSpinDirs.Length) ? rotorSpinDirs[i] : 1f;
                    rotors[i].Rotate(Vector3.up, dir * 2400f * dt, Space.Self);
                }
            }
        }

        if (muzzleFlashTimer > 0f)
        {
            muzzleFlashTimer -= dt;
            if (muzzleFlashTimer <= 0f && muzzleFlashGo != null) muzzleFlashGo.SetActive(false);
        }
        for (int i = activeTracers.Count - 1; i >= 0; i--)
        {
            DroneTracerFx fx = activeTracers[i];
            fx.Life -= dt;
            if (fx.Go != null && fx.Velocity.sqrMagnitude > 1f)
            {
                fx.Go.transform.position += fx.Velocity * dt;
            }
            if (fx.Life <= 0f || fx.Go == null)
            {
                if (fx.Go != null)
                {
                    if (tracerPool.Count < 12)
                    {
                        if (fx.Trail != null) fx.Trail.Clear();
                        fx.Go.SetActive(false);
                        tracerPool.Enqueue(fx);
                    }
                    else
                    {
                        Destroy(fx.Go);
                    }
                }
                activeTracers.RemoveAt(i);
            }
            else
            {
                activeTracers[i] = fx;
            }
        }

        hoverPhase += dt * 2.6f;
        float bobY = Mathf.Sin(hoverPhase) * 0.24f;

        if (playerTarget == null || (ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.IsLocalDead))
        {
            Vector3 idlePos = patrolCenter + new Vector3(Mathf.Sin(hoverPhase * 0.4f) * 2.5f, bobY, Mathf.Cos(hoverPhase * 0.4f) * 2.5f);
            transform.position = Vector3.Lerp(transform.position, idlePos, dt * 2.5f);
            return;
        }

        Vector3 toPlayer = playerTarget.position + Vector3.up * 1.4f - transform.position;
        float dist = toPlayer.magnitude;

        if (dist > 34f)
        {
            Vector3 p = transform.position;
            p.y = Mathf.Lerp(p.y, hoverBaseY + bobY, dt * 3f);
            transform.position = p;
            return;
        }

        Vector3 flatDir = new Vector3(toPlayer.x, 0f, toPlayer.z);
        if (flatDir.sqrMagnitude > 0.05f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatDir.normalized), dt * 6f);
        }
        if (gunAttachBone != null && toPlayer.sqrMagnitude > 0.25f)
        {
            Quaternion targetTurret = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            gunAttachBone.rotation = Quaternion.Slerp(gunAttachBone.rotation, targetTurret, dt * 10f);
        }

        strafeSwitchTimer -= dt;
        if (strafeSwitchTimer <= 0f)
        {
            strafeSwitchTimer = Random.Range(1.8f, 3.4f);
            strafeSign = -strafeSign;
        }

        Vector3 right = transform.right;
        Vector3 moveVec = right * (strafeSign * 3.8f);
        if (dist > 14f) moveVec += flatDir.normalized * 3.6f;
        else if (dist < 7.5f) moveVec -= flatDir.normalized * 2.8f;

        Vector3 nextPos = transform.position + moveVec * dt;
        nextPos.y = Mathf.Lerp(transform.position.y, hoverBaseY + bobY, dt * 4f);
        transform.position = nextPos;

        fireCooldown -= dt;
        if (fireCooldown <= 0f && dist <= 28f)
        {
            Vector3 targetChest = playerTarget.position + Vector3.up * 1.35f;
            Vector3 toChest = targetChest - transform.position;
            float rayLen = Mathf.Max(0.1f, toChest.magnitude - 0.55f);
            bool blocked = Physics.Raycast(transform.position, toChest.normalized, rayLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (!blocked)
            {
                // Haqiqiy jangovar dron kabi 3-4 o'qlik navbatcha (burst) ochiladi:
                fireCooldown = Random.Range(1.15f, 1.9f);
                burstShotsLeft = Random.Range(3, 5);
                burstTimer = 0f;
            }
            else
            {
                fireCooldown = 0.35f;
            }
        }

        // Navbatcha davomi: har 88 ms da bitta o'q uziladi:
        if (burstShotsLeft > 0 && playerTarget != null)
        {
            burstTimer -= dt;
            if (burstTimer <= 0f)
            {
                burstTimer = 0.088f;
                burstShotsLeft--;
                FireSingleBurstShot();
            }
        }
    }

    private static Transform FindDeepChild(Transform root, string exactName)
    {
        if (string.Equals(root.name, exactName, System.StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform f = FindDeepChild(root.GetChild(i), exactName);
            if (f != null) return f;
        }
        return null;
    }

    private void FireSingleBurstShot()
    {
        Vector3 muzzle = droneMuzzle != null ? droneMuzzle.position : (transform.position + transform.forward * 0.55f);
        Vector3 aimPoint = playerTarget.position + Vector3.up * 1.28f + Random.insideUnitSphere * 0.42f;
        Vector3 shotDir = (aimPoint - muzzle).normalized;

        Vector3 visualHitPoint = aimPoint;
        Vector3 hitNormal = -shotDir;
        bool hasWorldHit = false;
        Collider hitPlayerCollider = null;
        int hitCount = Physics.RaycastNonAlloc(muzzle, shotDir, droneRayBuf, 45f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        int bestIdx = -1;
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = droneRayBuf[i].collider;
            if (c == null || c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (droneRayBuf[i].distance < bestDist)
            {
                bestDist = droneRayBuf[i].distance;
                bestIdx = i;
            }
        }
        if (bestIdx >= 0)
        {
            Collider c = droneRayBuf[bestIdx].collider;
            visualHitPoint = droneRayBuf[bestIdx].point;
            hitNormal = droneRayBuf[bestIdx].normal;
            hasWorldHit = true;
            if (playerTarget != null && (c.transform == playerTarget || c.transform.IsChildOf(playerTarget)))
            {
                hitPlayerCollider = c;
            }
        }

        if (muzzleFlashGo != null)
        {
            muzzleFlashGo.SetActive(true);
            muzzleFlashTimer = 0.045f;
        }

        if (spatialAudio != null)
        {
            AudioClip shotClip = TacticalAudioBank.GetWeaponFireClip(WeaponId.ACR) ?? droneGunClip;
            if (shotClip != null)
            {
                spatialAudio.pitch = shotClip == droneGunClip ? Random.Range(0.95f, 1.08f) : Random.Range(1.18f, 1.32f);
                spatialAudio.PlayOneShot(shotClip, 0.90f);
            }
        }

        SpawnDroneTracer(muzzle, visualHitPoint);
        BallisticPool pool = BallisticPool.GetOrCreate();
        pool.SpawnBullet(muzzle, visualHitPoint, hitNormal, hasWorldHit, hasWorldHit && hitPlayerCollider == null);

        if (hitPlayerCollider != null && Random.value < 0.35f)
        {
            ArenaMatchManager.Instance?.ApplyLocalDamageFromBot("DRON_ROBOT", 5f, false, transform.position);
        }
    }

    private void SpawnDroneTracer(Vector3 start, Vector3 end)
    {
        Vector3 delta = end - start;
        float dist = delta.magnitude;
        if (dist < 0.25f) return;
        Vector3 dir = delta / dist;

        if (cachedDroneTracerMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedDroneTracerMat = new Material(sh) { color = new Color(1.0f, 0.58f, 0.18f) };
            cachedDroneTracerMat.EnableKeyword("_EMISSION");
            if (cachedDroneTracerMat.HasProperty("_EmissionColor")) cachedDroneTracerMat.SetColor("_EmissionColor", new Color(1.0f, 0.45f, 0.10f) * 8f);
        }
        if (cachedDroneTrailMat == null)
        {
            Shader trSh = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            cachedDroneTrailMat = new Material(trSh) { color = new Color(1.0f, 0.55f, 0.14f, 0.92f) };
        }

        DroneTracerFx fxItem;
        if (tracerPool.Count > 0)
        {
            fxItem = tracerPool.Dequeue();
        }
        else
        {
            GameObject tracer = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            tracer.name = "DroneTracerRound";
            Destroy(tracer.GetComponent<Collider>());
            tracer.transform.localScale = new Vector3(0.036f, 0.16f, 0.036f);
            Renderer r = tracer.GetComponent<Renderer>();
            r.sharedMaterial = cachedDroneTracerMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            TrailRenderer tr = tracer.AddComponent<TrailRenderer>();
            tr.time = 0.08f;
            tr.startWidth = 0.055f;
            tr.endWidth = 0.01f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.sharedMaterial = cachedDroneTrailMat;
            fxItem = new DroneTracerFx { Go = tracer, Trail = tr };
        }

        if (fxItem.Go == null) return;
        fxItem.Go.transform.position = start;
        fxItem.Go.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
        if (!fxItem.Go.activeSelf) fxItem.Go.SetActive(true);
        if (fxItem.Trail != null) fxItem.Trail.Clear();

        const float speed = 155f;
        fxItem.Velocity = dir * speed;
        fxItem.Life = Mathf.Min(0.45f, dist / speed);
        activeTracers.Add(fxItem);
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (isDestroyed || amount <= 0f) return;
        hp -= amount;
        ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, hp <= 0f);

        if (hp <= 0f)
        {
            ExplodeAndShatter();
        }
    }

    private void ExplodeAndShatter()
    {
        isDestroyed = true;
        for (int i = activeTracers.Count - 1; i >= 0; i--)
        {
            if (activeTracers[i].Go != null) Destroy(activeTracers[i].Go);
        }
        activeTracers.Clear();
        while (tracerPool.Count > 0)
        {
            DroneTracerFx pooled = tracerPool.Dequeue();
            if (pooled.Go != null) Destroy(pooled.Go);
        }
        Vector3 pos = transform.position;

        AudioClip boomClip = TacticalAudioBank.GetRocketExplodeClip();
        if (boomClip != null)
        {
            AudioSource.PlayClipAtPoint(boomClip, pos, 0.82f);
        }
        if (droneShatterClip != null)
        {
            AudioSource.PlayClipAtPoint(droneShatterClip, pos, 0.95f);
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            float d = Vector3.Distance(pos, cam.transform.position);
            if (d < 22f) PlayerCameraRig.AddCameraShake((1f - d / 22f) * 0.85f);
        }

        // Haqiqiy WarFX portlash effekti (yoki zaxira sharcha):
        if (!TacticalVfxBank.SpawnDroneExplosion(pos, 1.35f))
        {
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.transform.position = pos;
            Destroy(flash.GetComponent<Collider>());
            flash.AddComponent<BlastFlashFade>();
        }

        // Modelning HAQIQIY qismlari (vintlar, qanotlar, korpus, oyoqlar) ajratilib fizika bilan sochiladi:
        ScatterRealModelParts(pos);

        // Uchqun chaqnashi uchun 5 ta mayda yonuvchi parcha:
        for (int i = 0; i < 5; i++)
        {
            GameObject part = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            part.name = "DroneShatteredPiece";
            part.transform.position = pos + Random.insideUnitSphere * 0.25f;
            part.transform.localScale = new Vector3(
                Random.Range(0.06f, 0.20f),
                Random.Range(0.03f, 0.10f),
                Random.Range(0.08f, 0.24f));
            Destroy(part.GetComponent<Collider>());
            part.AddComponent<BlastDebrisChunk>();
        }

        ArenaMatchManager.Instance?.NotifyBotKilled("DRON_ROBOT", false);
        Destroy(gameObject);
    }

    private void ScatterRealModelParts(Vector3 blastPos)
    {
        Renderer[] partRends = GetComponentsInChildren<Renderer>(false);
        if (partRends.Length == 0) return;

        List<Renderer> candidates = new List<Renderer>(partRends.Length);
        for (int i = 0; i < partRends.Length; i++)
        {
            Renderer r = partRends[i];
            if (r != null && r.enabled) candidates.Add(r);
        }
        // Eng katta hajmli 14 qism ajratiladi (birinchi 2 ta katta bo'lak olov va qora tutun bilan yonib tushadi!):
        candidates.Sort(CompareBoundsVolumeDesc);
        int maxParts = Mathf.Min(14, candidates.Count);
        for (int i = 0; i < maxParts; i++)
        {
            ScatterRealPart(candidates[i], blastPos, attachBurningTrail: i < 2);
        }
    }

    private static int CompareBoundsVolumeDesc(Renderer a, Renderer b)
    {
        Vector3 sa = a.bounds.size;
        Vector3 sb = b.bounds.size;
        float va = sa.x * sa.y * sa.z;
        float vb = sb.x * sb.y * sb.z;
        return vb.CompareTo(va);
    }

    private void ScatterRealPart(Renderer rend, Vector3 blastPos, bool attachBurningTrail = false)
    {
        GameObject go = rend.gameObject;
        Bounds wb = rend.bounds;
        go.transform.SetParent(null, true);
        go.name = "DroneRealPart";
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Rigidbody rb = go.AddComponent<Rigidbody>();
        float volume = Mathf.Max(0.0004f, wb.size.x * wb.size.y * wb.size.z);
        rb.mass = Mathf.Clamp(volume * 140f, 0.15f, 1.6f);
        rb.linearDamping = 0.55f;
        rb.angularDamping = 0.6f;
        rb.maxAngularVelocity = 18f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        BoxCollider col = go.AddComponent<BoxCollider>();
        Vector3 ls = go.transform.lossyScale;
        col.center = go.transform.InverseTransformPoint(wb.center);
        col.size = new Vector3(
            Mathf.Clamp(wb.size.x / Mathf.Max(0.0001f, ls.x), 0.035f, 3f),
            Mathf.Clamp(wb.size.y / Mathf.Max(0.0001f, ls.y), 0.035f, 3f),
            Mathf.Clamp(wb.size.z / Mathf.Max(0.0001f, ls.z), 0.035f, 3f));

        // Portlash silkinishini massadan mustaqil, xavfsiz TEZLIK bilan beramiz:
        Vector3 blastDir = wb.center - blastPos;
        float bd = blastDir.magnitude;
        blastDir = bd > 0.001f ? blastDir / bd : Random.onUnitSphere;
        blastDir.y = Mathf.Abs(blastDir.y) * 0.5f + 0.55f;
        blastDir.Normalize();
        float speed = Random.Range(4.5f, 9.0f) * Mathf.Lerp(1.2f, 0.75f, Mathf.Clamp01(rb.mass / 1.6f));
        rb.linearVelocity = blastDir * speed;
        rb.angularVelocity = Random.insideUnitSphere * Random.Range(5f, 13f);

        go.AddComponent<DroneRealPartDebris>();
        if (attachBurningTrail)
        {
            TacticalVfxBank.SpawnTimedExplosionFire(wb.center, 0.42f, burnSeconds: 2.0f, snapToGround: false, attachTo: go.transform);
        }
    }

    private static void EnsureClips()
    {
        if (droneGunClip == null)
        {
            // Taktik pistolet-pulemyot dron o'qi (44.1 kHz): metall qulf zarbasi + keskin o'q chirsillashi + past zarb:
            const int sr = 44100;
            int n = Mathf.RoundToInt(sr * 0.15f);
            float[] d = new float[n];
            System.Random rng = new System.Random(7741);
            float lp = 0f;
            float hp = 0f;
            float prev = 0f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, raw, 0.12f);
                hp = 0.80f * (hp + raw - prev);
                prev = raw;
                phase += (Mathf.Lerp(210f, 52f, Mathf.Pow(t, 0.45f)) * 2f * Mathf.PI) / sr;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 22f) * 0.72f;
                float snap = hp * Mathf.Exp(-t * 48f) * 0.82f;
                float mech = Mathf.Sin(t * 2f * Mathf.PI * 1450f) * Mathf.Exp(-t * 65f) * 0.24f;
                float tail = lp * Mathf.Exp(-t * 14f) * 0.45f;
                d[i] = Mathf.Clamp((float)System.Math.Tanh((thump + snap + mech + tail) * 1.85f) * 0.92f, -1f, 1f);
            }
            droneGunClip = AudioClip.Create("Drone_Gunshot44", n, 1, sr, false);
            droneGunClip.SetData(d, 0);
        }
        if (droneHoverClip == null)
        {
            // Avval haqiqiy yozib olingan CC0 kvadrokopter dron WAV faylini yuklaymiz (Assets/Resources/Audio/Drone_Hover.wav):
            droneHoverClip = TacticalAudioBank.GetDroneHoverClip();
        }
        if (droneHoverClip == null)
        {
            // Zaxira: 4-parrakli jangovar kvadrokopter ovozi (44.1 kHz, 2 soniya uzluksiz loop):
            // 4 ta bir-biridan biroz farq qiluvchi brushless rotor + parrak havo kesish shovqini + nozik ESC motor hushtagi:
            const int sr = 44100;
            int n = sr * 2;
            float[] d = new float[n];
            System.Random rng = new System.Random(9917);
            float[] rotorHz = { 156f, 163f, 171f, 178f };
            float[] rotorPhase = { 0f, 1.1f, 2.4f, 4.1f };
            float airLp1 = 0f;
            float airLp2 = 0f;
            float chopHp = 0f;
            float prevRaw = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float twoPiT = 2f * Mathf.PI * t;

                // 4 ta parrak birgalikda haqiqiy "bzzzz-vrrrr" tebranish (beating) hosil qiladi:
                float bladeHarmonics = 0f;
                for (int r = 0; r < 4; r++)
                {
                    float baseAng = twoPiT * rotorHz[r] + rotorPhase[r];
                    bladeHarmonics += 0.28f * Mathf.Sin(baseAng)
                                    + 0.19f * Mathf.Sin(2f * baseAng + 0.4f)
                                    + 0.12f * Mathf.Sin(3f * baseAng + 0.9f)
                                    + 0.06f * Mathf.Sin(4f * baseAng + 1.5f);
                }
                bladeHarmonics *= 0.30f;

                // Parrak shamol kesish (prop-wash) shovqini — bandpass filtr + rotor zarbasi modulyatsiyasi:
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                airLp1 = Mathf.Lerp(airLp1, raw, 0.16f);
                airLp2 = Mathf.Lerp(airLp2, raw, 0.032f);
                float midAir = airLp1 - airLp2;
                chopHp = 0.72f * (chopHp + raw - prevRaw);
                prevRaw = raw;

                float chopMod = 0.72f + 0.17f * Mathf.Sin(twoPiT * 28f) + 0.11f * Mathf.Sin(twoPiT * 33f + 0.7f);
                float propWash = (midAir * 0.78f + chopHp * 0.18f) * chopMod;

                // Brushless motor / ESC yuqori chastotali nozik chinqirig'i (FPV/harbiy dronlarga xos):
                float escWhine = (0.026f * Mathf.Sin(twoPiT * 2240f) + 0.018f * Mathf.Sin(twoPiT * 2380f + 1.2f))
                               * (0.85f + 0.15f * Mathf.Sin(twoPiT * 6f));

                float sample = bladeHarmonics * chopMod + propWash + escWhine;
                d[i] = Mathf.Clamp((float)System.Math.Tanh(sample * 1.45f) * 0.78f, -1f, 1f);
            }
            droneHoverClip = AudioClip.Create("Drone_Hover44", n, 1, sr, false);
            droneHoverClip.SetData(d, 0);
        }
        if (droneShatterClip == null)
        {
            // Dron portlashi: elektr uchqun qisqa tutashuvi + metall parcha sinishi + rotor to'xtash hushtagi + zarb:
            const int sr = 44100;
            int n = Mathf.RoundToInt(sr * 0.72f);
            float[] d = new float[n];
            System.Random rng = new System.Random(4421);
            float lp = 0f;
            float hp = 0f;
            float prev = 0f;
            float whinePhase = 0f;
            float boomPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)n;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, raw, 0.08f);
                hp = 0.78f * (hp + raw - prev);
                prev = raw;

                boomPhase += (Mathf.Lerp(135f, 34f, Mathf.Pow(u, 0.45f)) * 2f * Mathf.PI) / sr;
                whinePhase += (Mathf.Lerp(2100f, 340f, Mathf.Pow(u, 0.55f)) * 2f * Mathf.PI) / sr;

                float boom = Mathf.Sin(boomPhase) * Mathf.Exp(-t * 5.8f) * 0.74f;
                float crunch = lp * Mathf.Exp(-t * 4.5f) * 0.65f;
                float sparks = hp * Mathf.Exp(-t * 14f) * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 95f))) * 0.55f;
                float motorDie = Mathf.Sin(whinePhase) * Mathf.Exp(-t * 4.8f) * 0.22f;
                d[i] = Mathf.Clamp((float)System.Math.Tanh((boom + crunch + sparks + motorDie) * 1.6f) * 0.92f, -1f, 1f);
            }
            droneShatterClip = AudioClip.Create("Drone_Shatter44", n, 1, sr, false);
            droneShatterClip.SetData(d, 0);
        }
    }
}

/// <summary>
/// Drondan ko'chib tushgan HAQIQIY qism: 2.6 s fizika bilan uchib-yiqiladi,
/// so'ng tinib, 0.55 s ichida kichrayib yo'qoladi (o'yin maydonini ifloslantirmaydi).
/// </summary>
public class DroneRealPartDebris : MonoBehaviour
{
    private float age;
    private const float SettleTime = 2.6f;
    private const float FadeTime = 0.55f;
    private Rigidbody rb;
    private Collider col;
    private Vector3 baseScale;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        baseScale = transform.localScale;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= SettleTime)
        {
            if (rb != null)
            {
                rb.isKinematic = true;
                if (col != null) col.enabled = false;
                rb = null;
            }
            float u = Mathf.Clamp01((age - SettleTime) / FadeTime);
            transform.localScale = baseScale * (1f - u);
            if (u >= 1f) Destroy(gameObject);
        }
    }
}
