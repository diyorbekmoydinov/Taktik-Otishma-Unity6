using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sci-Fi Lazer / Plazma Quroli tizimi:
/// - Avtomat otish (Chap tugma), Nishonga olish / ADS (O'ng tugma), Qayta o'qlash ([R])
/// - Yorqin neon lazer nuri (LineRenderer), og'iz chaqnashi (Muzzle Flash), tepish (Recoil) va chayqalish (Sway)
/// - Ovoz fayli qo'yilmagan bo'lsa ham tayyor sintez qilingan Sci-Fi lazer ovozini chiqaradi!
/// </summary>
public class SciFiWeapon : MonoBehaviour
{
    [Header("Qurol Xususiyatlari")]
    public string weaponName = "MK-1 Plasma Rifle";
    public bool isAutomatic = true;
    public float damage = 25f;
    public float fireRate = 9f; // Soniyasiga nechta o'q
    public float range = 150f;
    public int magazineSize = 30;
    public float reloadTime = 1.5f;

    [Header("Nishonga Olish (ADS) va Pozitsiyalar")]
    public Camera playerCamera;
    public Transform muzzlePoint;
    public bool attachedToCharacterHand = false;
    public Vector3 hipLocalPos = new Vector3(0.28f, -0.24f, 0.52f);
    public Vector3 adsLocalPos = new Vector3(0.0f, -0.17f, 0.42f);
    public float normalFov = 70f;
    public float adsFov = 50f;

    [Header("Tepish (Recoil) va Harakat Effekti")]
    public float recoilKickZ = 0.07f;
    public float recoilKickUp = 2.2f;
    public float swayAmount = 0.015f;

    [Header("Lazer Nuri va Ovozlar (Ixtiyoriy)")]
    public Color laserColor = new Color(0.15f, 0.92f, 1.0f, 1f);
    public AudioClip fireClip;
    public AudioClip reloadClip;

    public int CurrentAmmo { get; private set; }
    public bool IsReloading { get; private set; }
    public float ReloadProgress { get; private set; }
    public float LastHitTime { get; private set; } = -10f;
    public float CurrentSpread { get; private set; }
    public bool InputEnabled { get; set; } = true;
    public System.Action<Vector3, Vector3, Vector3, bool> OnShotFired;

    private float nextFireTime = 0f;
    private Vector3 currentRecoilOffset;
    private float currentRecoilRotX;
    private float bobTimer = 0f;
    private PlayerMovement playerMove;
    private AudioSource audioSource;
    private Light muzzleLight;
    private LineRenderer laserLine;

    private static Material cachedLaserMat;
    private static AudioClip generatedLaserClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedLaserMat = null;
        generatedLaserClip = null;
    }

    void Awake()
    {
        CurrentAmmo = magazineSize;
        playerMove = GetComponentInParent<PlayerMovement>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 1.0f;
    }

    void Start()
    {
        if (playerMove == null) playerMove = GetComponentInParent<PlayerMovement>();
        if (playerCamera == null) playerCamera = Camera.main;
        if (!attachedToCharacterHand)
        {
            transform.localPosition = hipLocalPos;
        }
        SetupMuzzleFlashAndLaser();
    }

    private void SetupMuzzleFlashAndLaser()
    {
        GameObject lightObj = new GameObject("MuzzleFlashLight");
        lightObj.transform.SetParent(muzzlePoint != null ? muzzlePoint : transform, false);
        muzzleLight = lightObj.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.color = laserColor;
        muzzleLight.range = 6.5f;
        muzzleLight.intensity = 5.0f;
        muzzleLight.enabled = false;

        GameObject tracerObj = new GameObject("LaserTracer");
        tracerObj.transform.SetParent(transform, false);
        laserLine = tracerObj.AddComponent<LineRenderer>();
        laserLine.positionCount = 2;
        laserLine.startWidth = 0.035f;
        laserLine.endWidth = 0.014f;
        laserLine.useWorldSpace = true;
        laserLine.enabled = false;
        laserLine.sharedMaterial = GetLaserMaterial();
        laserLine.startColor = Color.white;
        laserLine.endColor = laserColor;
    }

    private Material GetLaserMaterial()
    {
        if (cachedLaserMat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            cachedLaserMat = new Material(s);
            if (cachedLaserMat.HasProperty("_BaseColor")) cachedLaserMat.SetColor("_BaseColor", Color.white * 2.2f);
            cachedLaserMat.color = Color.white;
        }
        return cachedLaserMat;
    }

    void Update()
    {
        if (!InputEnabled || Cursor.lockState != CursorLockMode.Locked) return;

        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;
        if (mouse == null || kb == null) return;

        bool isAiming = !IsReloading && mouse.rightButton.isPressed;
        UpdateTransformAndFov(mouse, isAiming);

        CurrentSpread = Mathf.MoveTowards(CurrentSpread, isAiming ? 0.1f : 1.0f, Time.deltaTime * 6f);

        if (IsReloading) return;

        if (kb.rKey.wasPressedThisFrame && CurrentAmmo < magazineSize)
        {
            StartCoroutine(ReloadRoutine());
            return;
        }

        bool wantFire = isAutomatic ? mouse.leftButton.isPressed : mouse.leftButton.wasPressedThisFrame;
        if (wantFire && Time.time >= nextFireTime)
        {
            if (CurrentAmmo <= 0)
            {
                StartCoroutine(ReloadRoutine());
                return;
            }
            nextFireTime = Time.time + (1f / Mathf.Max(0.1f, fireRate));
            FireShot();
        }
    }

    private void UpdateTransformAndFov(Mouse mouse, bool isAiming)
    {
        if (attachedToCharacterHand)
        {
            return;
        }

        Vector3 baseTarget = isAiming ? adsLocalPos : hipLocalPos;

        // Sichqoncha burilishiga mos yengil qurol chayqalishi (Sway):
        Vector2 mDelta = mouse.delta.ReadValue();
        float swayScale = isAiming ? swayAmount * 0.25f : swayAmount;
        Vector3 sway = new Vector3(
            Mathf.Clamp(-mDelta.x * swayScale * 0.15f, -0.04f, 0.04f),
            Mathf.Clamp(-mDelta.y * swayScale * 0.15f, -0.04f, 0.04f),
            0f);

        // Yurganda yengil silkinish (Walk Bob):
        Vector3 bob = Vector3.zero;
        if (playerMove != null && playerMove.IsMoving && !isAiming)
        {
            float freq = playerMove.IsSprinting ? 13f : 8.5f;
            float amp = playerMove.IsSprinting ? 0.018f : 0.010f;
            bobTimer += Time.deltaTime * freq;
            bob.x = Mathf.Cos(bobTimer * 0.5f) * amp;
            bob.y = Mathf.Abs(Mathf.Sin(bobTimer)) * amp;
        }

        // Qayta o'qlash paytida qurolni pastga tushirish animatsiyasi:
        float reloadDropY = IsReloading ? -0.14f : 0f;
        float reloadTiltX = IsReloading ? 24f : 0f;

        currentRecoilOffset = Vector3.Lerp(currentRecoilOffset, Vector3.zero, Time.deltaTime * 16f);
        currentRecoilRotX = Mathf.Lerp(currentRecoilRotX, 0f, Time.deltaTime * 14f);

        transform.localPosition = Vector3.Lerp(
            transform.localPosition,
            baseTarget + sway + bob + currentRecoilOffset + new Vector3(0f, reloadDropY, 0f),
            Time.deltaTime * 14f);

        Quaternion targetRot = Quaternion.Euler(-currentRecoilRotX + reloadTiltX, 0f, 0f);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, Time.deltaTime * 14f);

        if (playerCamera != null)
        {
            float targetFov = isAiming ? adsFov : normalFov;
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, Time.deltaTime * 12f);
        }
    }

    private void FireShot()
    {
        CurrentAmmo--;
        CurrentSpread = Mathf.Min(2.4f, CurrentSpread + 0.65f);
        currentRecoilOffset += new Vector3(0f, 0.008f, -recoilKickZ);
        currentRecoilRotX += recoilKickUp;

        if (audioSource != null)
        {
            if (fireClip != null)
            {
                audioSource.pitch = Random.Range(0.95f, 1.07f);
                audioSource.PlayOneShot(fireClip, 0.8f);
            }
            else if (attachedToCharacterHand)
            {
                audioSource.pitch = Random.Range(0.95f, 1.06f);
                audioSource.PlayOneShot(TacticalAudioBank.GetRifleShotClip(), 0.78f);
            }
            else
            {
                audioSource.pitch = Random.Range(0.95f, 1.07f);
                audioSource.PlayOneShot(GetOrCreateSciFiLaserClip(), 0.55f);
            }
        }

        Vector3 beamStart = muzzlePoint != null
            ? muzzlePoint.position
            : transform.TransformPoint(new Vector3(0f, 0.05f, 0.45f));

        Vector3 rayDir = playerCamera != null ? playerCamera.transform.forward : transform.forward;
        Vector3 rayOrigin = playerCamera != null
            ? playerCamera.transform.position + rayDir * (attachedToCharacterHand ? 0.9f : 0f)
            : beamStart;
        Vector3 beamEnd = rayOrigin + rayDir * range;
        Vector3 hitNormal = -rayDir;
        bool hasHit = false;

        bool hitLivingTarget = false;
        if (Physics.Raycast(rayOrigin, rayDir, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform playerRoot = playerMove != null ? playerMove.transform : null;
            if (playerRoot == null || !hit.transform.IsChildOf(playerRoot))
            {
                beamEnd = hit.point;
                hitNormal = hit.normal;
                hasHit = true;

                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    hitLivingTarget = true;
                    target.TakeDamage(damage, hit.point, hit.normal);
                    LastHitTime = Time.time;
                }
                else
                {
                    SpawnImpactSparks(hit.point, hit.normal);
                }
            }
        }

        if (attachedToCharacterHand)
        {
            BallisticPool pool = BallisticPool.GetOrCreate();
            Vector3 toTarget = beamEnd - beamStart;
            float distToTarget = toTarget.magnitude;
            Vector3 bulletStart = distToTarget > 0.05f
                ? beamStart + (toTarget / distToTarget) * Mathf.Min(0.42f, distToTarget * 0.45f)
                : beamStart;
            pool.SpawnBullet(bulletStart, beamEnd, hitNormal, hasHit, !hitLivingTarget);
            pool.EjectCasing(beamStart - transform.forward * 0.28f, transform.rotation);
        }

        OnShotFired?.Invoke(beamStart, beamEnd, hitNormal, hasHit);
        StartCoroutine(ShowTracerAndFlashRoutine(beamStart, beamEnd));
    }

    private IEnumerator ShowTracerAndFlashRoutine(Vector3 start, Vector3 end)
    {
        if (muzzleLight != null) muzzleLight.enabled = true;
        if (laserLine != null)
        {
            laserLine.SetPosition(0, start);
            laserLine.SetPosition(1, end);
            laserLine.enabled = true;
        }

        yield return new WaitForSeconds(0.055f);

        if (muzzleLight != null) muzzleLight.enabled = false;
        if (laserLine != null) laserLine.enabled = false;
    }

    private IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        ReloadProgress = 0f;

        if (reloadClip != null && audioSource != null)
        {
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(reloadClip, 0.8f);
        }

        bool magOutPlayed = false;
        bool magInPlayed = false;
        bool boltPlayed = false;
        float elapsed = 0f;
        while (elapsed < reloadTime)
        {
            elapsed += Time.deltaTime;
            ReloadProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, reloadTime));

            if (reloadClip == null && audioSource != null)
            {
                if (!magOutPlayed && ReloadProgress >= 0.10f)
                {
                    magOutPlayed = true;
                    audioSource.pitch = Random.Range(0.96f, 1.04f);
                    audioSource.PlayOneShot(TacticalAudioBank.GetReloadMagOutClip(), 0.85f);
                }
                else if (!magInPlayed && ReloadProgress >= 0.52f)
                {
                    magInPlayed = true;
                    audioSource.pitch = Random.Range(0.97f, 1.03f);
                    audioSource.PlayOneShot(TacticalAudioBank.GetReloadMagInClip(), 0.90f);
                }
                else if (!boltPlayed && ReloadProgress >= 0.82f)
                {
                    boltPlayed = true;
                    audioSource.pitch = Random.Range(0.96f, 1.04f);
                    audioSource.PlayOneShot(TacticalAudioBank.GetReloadBoltRackClip(), 0.92f);
                }
            }

            yield return null;
        }

        CurrentAmmo = magazineSize;
        IsReloading = false;
        ReloadProgress = 0f;
    }

    private void SpawnImpactSparks(Vector3 point, Vector3 normal)
    {
        GameObject spark = new GameObject("LaserImpactSpark");
        spark.transform.position = point + normal * 0.02f;
        spark.transform.rotation = Quaternion.LookRotation(normal);

        Light hitGlow = spark.AddComponent<Light>();
        hitGlow.type = LightType.Point;
        hitGlow.color = laserColor;
        hitGlow.range = 3.0f;
        hitGlow.intensity = 2.8f;

        ParticleSystem ps = spark.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = 0.22f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        main.startColor = laserColor;
        main.gravityModifier = 0.6f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.02f;

        ParticleSystemRenderer psr = spark.GetComponent<ParticleSystemRenderer>();
        if (psr != null) psr.sharedMaterial = GetLaserMaterial();

        ps.Play();
        Destroy(spark, 0.45f);
    }

    private static AudioClip GetOrCreateSciFiLaserClip()
    {
        if (generatedLaserClip != null) return generatedLaserClip;

        const int sampleRate = 22050;
        const float duration = 0.14f;
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];

        float phase = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)samples;
            float freq = Mathf.Lerp(1450f, 220f, Mathf.Pow(t, 0.55f));
            phase += (freq * Mathf.PI * 2f) / sampleRate;
            float env = (1f - t) * (1f - t);
            data[i] = Mathf.Sin(phase) * env * 0.45f;
        }

        generatedLaserClip = AudioClip.Create("SciFiLaserSynth", samples, 1, sampleRate, false);
        generatedLaserClip.SetData(data, 0);
        return generatedLaserClip;
    }
}
