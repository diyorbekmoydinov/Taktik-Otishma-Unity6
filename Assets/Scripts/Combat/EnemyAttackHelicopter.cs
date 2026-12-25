using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dushman Jangovar Vertolyoti — Boss ("KOBRA-01" Attack Gunship):
/// - Real 3D attack-helicopter.glb modeli + aylanuvchi rotor + real Helicopter_Loop.ogg 3D ovozi
/// - O'yinchi atrofida 26-34 m balandlikda aylanib uchadi, 30mm pulemyot va tutunli raketalar otadi!
/// - RPG-7 (3-4 ta raketa), o'qotar qurollar yoki o'yinchi vertolyoti bilan urib tushirish mumkin:
///   45% jondan pastda qora tutun va olov chiqaradi, 0 jonda aylanib yerga qulab ulkan portlaydi!
/// </summary>
public class EnemyAttackHelicopter : MonoBehaviour, IDamageable
{
    public static readonly List<EnemyAttackHelicopter> ActiveHostileHelis = new List<EnemyAttackHelicopter>(4);

    public string BossName { get; private set; } = "KOBRA-01 JANGOVAR VERTOLYOT";
    public float MaxHealth { get; private set; } = 1200f;
    public float CurrentHealth { get; private set; } = 1200f;
    public bool IsCrashing { get; private set; }
    public bool IsDestroyed { get; private set; }
    public Vector3 Velocity { get; private set; }

    private Transform playerTarget;
    private Transform visualPivot;
    private Transform mainRotorPivot;
    private AudioSource engineAudio;
    private AudioSource weaponAudio;
    private Light searchLight;
    private GameObject damageSmokeObj;
    private GameObject damageFireObj;

    private float orbitAngle;
    private float orbitSign = 1f;
    private float orbitSwitchTimer = 9f;
    private float desiredAltitude = 27f;
    private float gunCooldown = 2.4f;
    private int gunBurstLeft;
    private float gunShotTimer;
    private float rocketCooldown = 6.5f;
    private float rotorSpinDeg;

    private float crashTimer;
    private float crashSpinSpeed;
    private Vector3 crashVel;
    private bool damageVfxSpawned;

    private static Texture2D solidTex;
    private static GUIStyle bossBarStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveHostileHelis.Clear();
        solidTex = null;
        bossBarStyle = null;
    }

    void OnEnable()
    {
        if (!ActiveHostileHelis.Contains(this)) ActiveHostileHelis.Add(this);
    }

    void OnDisable()
    {
        ActiveHostileHelis.Remove(this);
    }

    public static EnemyAttackHelicopter SpawnBoss(Vector3 spawnPos, Transform playerTr, float maxHp = 1200f, string title = "KOBRA-01 JANGOVAR VERTOLYOT")
    {
        GameObject go = new GameObject("EnemyAttackHelicopter_Boss");
        EnemyAttackHelicopter heli = go.AddComponent<EnemyAttackHelicopter>();
        heli.Initialize(spawnPos, playerTr, maxHp, title);
        return heli;
    }

    public Vector3 GetCenterWorldPos()
    {
        return transform.position + Vector3.up * 1.8f;
    }

    public void Initialize(Vector3 startPos, Transform target, float maxHp, string title)
    {
        BossName = title;
        MaxHealth = Mathf.Max(400f, maxHp);
        CurrentHealth = MaxHealth;
        playerTarget = target;
        orbitAngle = Random.Range(0f, Mathf.PI * 2f);
        orbitSign = Random.value < 0.5f ? 1f : -1f;
        transform.position = startPos;

        BuildVisual();

        BoxCollider hitCol = gameObject.AddComponent<BoxCollider>();
        hitCol.center = new Vector3(0f, 1.8f, 0f);
        hitCol.size = new Vector3(4.2f, 3.2f, 11.5f);

        engineAudio = gameObject.AddComponent<AudioSource>();
        engineAudio.playOnAwake = false;
        engineAudio.spatialBlend = 1.0f;
        engineAudio.minDistance = 16f;
        engineAudio.maxDistance = 155f;
        engineAudio.rolloffMode = AudioRolloffMode.Linear;
        engineAudio.loop = true;
        engineAudio.volume = 0.78f;
        AudioClip loopClip = TacticalAudioBank.GetHelicopterLoopClip();
        if (loopClip != null)
        {
            engineAudio.clip = loopClip;
            engineAudio.pitch = 0.94f;
            engineAudio.Play();
        }

        weaponAudio = gameObject.AddComponent<AudioSource>();
        weaponAudio.playOnAwake = false;
        weaponAudio.spatialBlend = 0.92f;
        weaponAudio.minDistance = 18f;
        weaponAudio.maxDistance = 140f;
        weaponAudio.rolloffMode = AudioRolloffMode.Linear;
    }

    private void BuildVisual()
    {
        GameObject pivot = new GameObject("HostileHeliPivot");
        pivot.transform.SetParent(transform, false);
        visualPivot = pivot.transform;

        GameObject prefab = RealisticPropHelper.LoadFirstAvailable(
            "CityProps/Mint/attack-helicopter",
            "CityProps/Mint/military-transport-helicopter");

        if (prefab != null)
        {
            GameObject model = RealisticPropHelper.SpawnFittedHorizontal(
                visualPivot, "AttackHeliMesh", prefab,
                new Vector3(11.5f, 4.4f, 15.5f),
                Vector3.zero, 0f,
                worldSpace: false, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: false);

            if (model != null)
            {
                Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] == null) continue;
                    rends[i].shadowCastingMode = ShadowCastingMode.Off;
                    Material[] mats = rends[i].materials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null) continue;
                        if (mats[m].HasProperty("_BaseColor"))
                        {
                            Color c = mats[m].GetColor("_BaseColor");
                            mats[m].SetColor("_BaseColor", new Color(c.r * 0.56f, c.g * 0.44f, c.b * 0.44f, c.a));
                        }
                    }
                }
            }
        }

        // Yuqorida aylanuvchi parrak diski (vizual blur rotor):
        GameObject rotorGo = new GameObject("HostileMainRotor");
        rotorGo.transform.SetParent(visualPivot, false);
        rotorGo.transform.localPosition = new Vector3(0f, 4.15f, 0.2f);
        mainRotorPivot = rotorGo.transform;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material bladeMat = new Material(sh) { color = new Color(0.10f, 0.11f, 0.12f) };
        for (int b = 0; b < 4; b++)
        {
            GameObject bl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bl.GetComponent<Collider>());
            bl.transform.SetParent(mainRotorPivot, false);
            bl.transform.localRotation = Quaternion.Euler(0f, b * 90f, 0f);
            bl.transform.localPosition = Quaternion.Euler(0f, b * 90f, 0f) * new Vector3(0f, 0f, 2.8f);
            bl.transform.localScale = new Vector3(0.32f, 0.05f, 5.6f);
            Renderer br = bl.GetComponent<Renderer>();
            br.sharedMaterial = bladeMat;
            br.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Qizil jangovar projektor va ogohlantiruvchi miltillovchi chiroq:
        GameObject lightGo = new GameObject("HostileSearchlight");
        lightGo.transform.SetParent(visualPivot, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.2f, 5.2f);
        searchLight = lightGo.AddComponent<Light>();
        searchLight.type = LightType.Point;
        searchLight.color = new Color(1.0f, 0.16f, 0.08f);
        searchLight.range = 24f;
        searchLight.intensity = 14f;
        searchLight.shadows = LightShadows.None;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDestroyed || IsCrashing || amount <= 0f) return;

        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        bool killed = CurrentHealth <= 0f;
        ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, killed);

        if (!damageVfxSpawned && CurrentHealth <= MaxHealth * 0.48f)
        {
            damageVfxSpawned = true;
            damageSmokeObj = TacticalVfxBank.SpawnAmbientSmokePlume(visualPivot, visualPivot.TransformPoint(new Vector3(0f, 2.5f, -1.8f)), 2.4f);
            damageFireObj = TacticalVfxBank.SpawnAmbientFire(visualPivot, visualPivot.TransformPoint(new Vector3(0f, 2.2f, -1.2f)), 1.9f);
        }

        if (killed)
        {
            StartCrash();
        }
    }

    private void StartCrash()
    {
        IsCrashing = true;
        crashTimer = 2.6f;
        crashSpinSpeed = Random.value < 0.5f ? 210f : -210f;
        crashVel = transform.forward * 14f + Vector3.down * 4f;

        TacticalVfxBank.SpawnRocketExplosion(GetCenterWorldPos(), 2.4f);
        AudioClip blast = TacticalAudioBank.GetRocketExplodeClip();
        if (blast != null) AudioSource.PlayClipAtPoint(blast, GetCenterWorldPos(), 1.0f);
        CinematicAtmosphereController.TriggerExplosionPunch(0.95f);

        if (damageFireObj == null && visualPivot != null)
        {
            damageFireObj = TacticalVfxBank.SpawnAmbientFire(visualPivot, GetCenterWorldPos(), 2.5f);
        }
    }

    void Update()
    {
        if (IsDestroyed) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && mgr.IsPaused) return;

        rotorSpinDeg = (rotorSpinDeg + (IsCrashing ? 680f : 1580f) * dt) % 360f;
        if (mainRotorPivot != null) mainRotorPivot.localRotation = Quaternion.Euler(0f, rotorSpinDeg, 0f);

        if (IsCrashing)
        {
            UpdateCrash(dt);
            return;
        }

        if (playerTarget == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) playerTarget = pm.transform;
            else return;
        }

        orbitSwitchTimer -= dt;
        if (orbitSwitchTimer <= 0f)
        {
            orbitSwitchTimer = Random.Range(7f, 13f);
            orbitSign = -orbitSign;
        }

        // O'yinchi atrofida keng doirada jangovar parvoz (agar o'yinchi vertolyotda bo'lsa, havoda teng balandlikda havo jangi!):
        FlyableHelicopterController playerHeli = FlyableHelicopterController.ActiveFlyingInstance;
        bool dogfightMode = playerHeli != null && playerHeli.IsFlying && !playerHeli.IsDestroyedOrCrashing;
        orbitAngle += orbitSign * (dogfightMode ? 0.48f : 0.42f) * dt;
        float orbitRadius = dogfightMode ? 52f : 42f;
        Vector3 anchorPos = dogfightMode ? playerHeli.transform.position : playerTarget.position;
        float targetY = dogfightMode
            ? Mathf.Clamp(anchorPos.y + 12f + Mathf.Sin(Time.time * 0.9f) * 3.5f, 24f, 64f)
            : (anchorPos.y + desiredAltitude + Mathf.Sin(Time.time * 0.9f) * 3.0f);
        Vector3 targetPos = new Vector3(
            anchorPos.x + Mathf.Cos(orbitAngle) * orbitRadius,
            targetY,
            anchorPos.z + Mathf.Sin(orbitAngle) * orbitRadius);

        Vector3 toGoal = targetPos - transform.position;
        Vector3 moveStep = Vector3.ClampMagnitude(toGoal * 1.45f, dogfightMode ? 30f : 24f) * dt;
        Velocity = dt > 0.0001f ? (moveStep / dt) : Vector3.zero;
        transform.position += moveStep;

        Vector3 aimCenter = dogfightMode ? playerHeli.GetCenterWorldPos() : (playerTarget.position + Vector3.up * 1.2f);
        Vector3 toPlayer = aimCenter - transform.position;
        Vector3 flatLook = new Vector3(toPlayer.x, 0f, toPlayer.z);
        if (flatLook.sqrMagnitude > 1f)
        {
            Quaternion targetYaw = Quaternion.LookRotation(flatLook.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetYaw, dt * 3.2f);
        }
        if (visualPivot != null)
        {
            float bank = -orbitSign * 16f;
            visualPivot.localRotation = Quaternion.Slerp(visualPivot.localRotation, Quaternion.Euler(14f, 0f, bank), dt * 3.5f);
        }

        if (searchLight != null)
        {
            searchLight.intensity = 10f + 8f * Mathf.Abs(Mathf.Sin(Time.time * 7f));
        }

        bool playerAlive = mgr == null || (!mgr.IsLocalDead && !mgr.IsOverlayOpen);
        if (!playerAlive) return;

        float distSq = toPlayer.sqrMagnitude;
        if (distSq > 145f * 145f) return;

        // 1. 30mm pulemyot navbatli otishi:
        if (gunBurstLeft > 0)
        {
            gunShotTimer -= dt;
            if (gunShotTimer <= 0f)
            {
                gunShotTimer = 0.11f;
                gunBurstLeft--;
                FireMinigunRound();
            }
        }
        else
        {
            gunCooldown -= dt;
            if (gunCooldown <= 0f)
            {
                gunCooldown = Random.Range(3.2f, 4.8f);
                gunBurstLeft = Random.Range(6, 10);
                gunShotTimer = 0f;
            }
        }

        // 2. Havodan-yerga tutunli raketa zarbasi:
        rocketCooldown -= dt;
        if (rocketCooldown <= 0f)
        {
            rocketCooldown = Random.Range(7.5f, 10.5f);
            LaunchAirToGroundRocket();
        }
    }

    private void FireMinigunRound()
    {
        if (playerTarget == null) return;
        FlyableHelicopterController playerHeli = FlyableHelicopterController.ActiveFlyingInstance;
        bool hitHeliMode = playerHeli != null && playerHeli.IsFlying && !playerHeli.IsDestroyedOrCrashing;
        Vector3 targetCenter = hitHeliMode ? playerHeli.GetCenterWorldPos() : (playerTarget.position + Vector3.up * 1.1f);

        Vector3 muzzle = transform.position + transform.forward * 4.5f + Vector3.up * 0.8f;
        Vector3 aimPos = targetCenter + Random.insideUnitSphere * (hitHeliMode ? 2.8f : 2.1f);
        Vector3 dir = (aimPos - muzzle).normalized;

        if (weaponAudio != null)
        {
            AudioClip clip = TacticalAudioBank.GetHelicopterCannonClip();
            if (clip != null)
            {
                weaponAudio.pitch = Random.Range(0.92f, 1.08f);
                weaponAudio.PlayOneShot(clip, 0.82f);
            }
        }

        BallisticPool.GetOrCreate().SpawnBullet(muzzle, aimPos, -dir, true, false);

        if (hitHeliMode)
        {
            if ((aimPos - targetCenter).sqrMagnitude <= 2.3f * 2.3f)
            {
                playerHeli.ApplyMissileDamage(5.5f, aimPos, "KOBRA-01 PULEMYOT");
            }
        }
        else if ((aimPos - targetCenter).sqrMagnitude <= 1.55f * 1.55f)
        {
            ArenaMatchManager.Instance?.ApplyLocalDamageFromBot("KOBRA-01 PULEMYOT", 9f, false, transform.position);
        }
    }

    private void LaunchAirToGroundRocket()
    {
        if (playerTarget == null) return;
        Vector3 origin = transform.position + transform.forward * 2.2f + transform.right * (Random.value < 0.5f ? -2.4f : 2.4f) + Vector3.up * 0.9f;

        FlyableHelicopterController playerHeli = FlyableHelicopterController.ActiveFlyingInstance;
        if (playerHeli != null && playerHeli.IsFlying && !playerHeli.IsDestroyedOrCrashing)
        {
            // Havo jangida o'yinchi vertolyotiga boshqariladigan havo-havo raketa uchiriladi (ekipajimiz CIWS bilan urib tushirishi mumkin!):
            Vector3 launchDir = (playerHeli.GetCenterWorldPos() - origin).normalized;
            HomingSamMissile.Spawn(origin, launchDir, playerHeli, transform, "KOBRA-01 RAKETA", missileDamage: 22f, topSpeed: 64f, turnDegPerSec: 118f);
            return;
        }

        Vector3 targetGround = playerTarget.position + new Vector3(Random.Range(-2.5f, 2.5f), 0.3f, Random.Range(-2.5f, 2.5f));
        Vector3 dir = (targetGround - origin).normalized;

        if (weaponAudio != null)
        {
            AudioClip launch = TacticalAudioBank.GetRocketLaunchClip();
            if (launch != null) weaponAudio.PlayOneShot(launch, 0.90f);
        }

        HostileAirRocket.Spawn(origin, dir, playerTarget);
    }

    private void UpdateCrash(float dt)
    {
        crashTimer -= dt;
        if (engineAudio != null) engineAudio.pitch = Mathf.MoveTowards(engineAudio.pitch, 0.35f, dt * 0.4f);

        transform.Rotate(Vector3.up, crashSpinSpeed * dt, Space.World);
        if (visualPivot != null) visualPivot.localRotation = Quaternion.Euler(36f, 0f, Mathf.Sign(crashSpinSpeed) * 32f);

        crashVel.y -= 18f * dt;
        transform.position += crashVel * dt;

        if (transform.position.y <= 1.2f || crashTimer <= 0f)
        {
            FinalExplosion();
        }
    }

    private void FinalExplosion()
    {
        if (IsDestroyed) return;
        IsDestroyed = true;
        if (engineAudio != null) engineAudio.Stop();

        Vector3 pos = transform.position + Vector3.up * 1.5f;
        TacticalVfxBank.SpawnRocketExplosion(pos, 3.8f);
        TacticalVfxBank.SpawnRocketExplosion(pos + Vector3.right * 3.0f, 3.0f);
        TacticalVfxBank.SpawnRocketExplosion(pos - Vector3.right * 3.0f, 2.8f);
        CreatureShockwaveRing.Spawn(transform.position, new Color(1.0f, 0.40f, 0.08f), 16f);
        CinematicAtmosphereController.TriggerExplosionPunch(1.4f);

        AudioClip blast = TacticalAudioBank.GetRocketExplodeClip();
        if (blast != null) AudioSource.PlayClipAtPoint(blast, pos, 1.0f);

        Camera cam = Camera.main;
        if (cam != null)
        {
            float d = Vector3.Distance(pos, cam.transform.position);
            if (d < 85f) PlayerCameraRig.AddCameraShake(Mathf.Clamp01(1f - d / 85f) * 1.75f);
        }

        ArenaMatchManager.Instance?.NotifyBotKilled("KOBRA-01 VERTOLYOT", false);
        Destroy(gameObject);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || IsDestroyed || IsCrashing) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsLocalDead || mgr.IsOverlayOpen)) return;
        if (playerTarget != null && (playerTarget.position - transform.position).sqrMagnitude > 165f * 165f) return;

        if (solidTex == null)
        {
            solidTex = new Texture2D(1, 1);
            solidTex.SetPixel(0, 0, Color.white);
            solidTex.Apply();
        }
        if (bossBarStyle == null)
        {
            bossBarStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            bossBarStyle.normal.textColor = new Color(1.0f, 0.86f, 0.82f);
        }

        float w = 340f;
        float h = 24f;
        float x = (Screen.width - w) * 0.5f;
        float y = 74f;
        float hp01 = Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, MaxHealth));

        GUI.color = new Color(0.06f, 0.03f, 0.04f, 0.84f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.92f, 0.16f, 0.10f, 0.94f);
        GUI.DrawTexture(new Rect(x + 2f, y + 2f, (w - 4f) * hp01, h - 4f), solidTex);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y, w, h), $"{BossName}  ({Mathf.CeilToInt(CurrentHealth)})", bossBarStyle);
    }
}

/// <summary>
/// KOBRA-01 dushman vertolyotidan uchadigan havodan-yerga raketa.
/// </summary>
public class HostileAirRocket : MonoBehaviour, IDamageable
{
    public static readonly List<HostileAirRocket> ActiveRockets = new List<HostileAirRocket>(16);
    private static Material cachedOrbMat;
    private static Material cachedTrailMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveRockets.Clear();
        cachedOrbMat = null;
        cachedTrailMat = null;
    }

    public bool IsActive => !exploded;
    public Vector3 Velocity => velocity;

    private Vector3 velocity;
    private Transform playerTarget;
    private float life = 5.0f;
    private float health = 20f;
    private bool exploded;

    void OnEnable()
    {
        if (!ActiveRockets.Contains(this)) ActiveRockets.Add(this);
    }

    void OnDisable()
    {
        ActiveRockets.Remove(this);
    }

    public static void Spawn(Vector3 pos, Vector3 dir, Transform playerTr)
    {
        if (cachedOrbMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedOrbMat = new Material(sh) { color = new Color(1.0f, 0.30f, 0.08f) };
            cachedOrbMat.EnableKeyword("_EMISSION");
            if (cachedOrbMat.HasProperty("_EmissionColor")) cachedOrbMat.SetColor("_EmissionColor", new Color(1.0f, 0.35f, 0.06f) * 6f);
        }
        if (cachedTrailMat == null)
        {
            Shader spr = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            cachedTrailMat = new Material(spr) { color = new Color(1.0f, 0.45f, 0.20f, 0.60f) };
        }

        GameObject go = new GameObject("HostileAirRocket");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(dir);

        SphereCollider sc = go.AddComponent<SphereCollider>();
        sc.radius = 0.65f;
        sc.isTrigger = false;

        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(orb.GetComponent<Collider>());
        orb.transform.SetParent(go.transform, false);
        orb.transform.localScale = new Vector3(0.24f, 0.24f, 0.58f);
        Renderer orbR = orb.GetComponent<Renderer>();
        orbR.sharedMaterial = cachedOrbMat;
        orbR.shadowCastingMode = ShadowCastingMode.Off;

        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.time = 0.60f;
        tr.startWidth = 0.28f;
        tr.endWidth = 0.90f;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.sharedMaterial = cachedTrailMat;

        HostileAirRocket r = go.AddComponent<HostileAirRocket>();
        r.velocity = dir.normalized * 36f;
        r.playerTarget = playerTr;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (exploded || amount <= 0f) return;
        health -= amount;
        if (health <= 0f)
        {
            ArenaMatchManager.Instance?.TriggerLocalHitFeedback(false, true);
            Explode(transform.position, interceptedMidAir: true);
        }
    }

    void Update()
    {
        if (exploded) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        life -= dt;
        Vector3 prev = transform.position;
        Vector3 step = velocity * dt;
        float dist = step.magnitude;

        if (life <= 0f || prev.y <= 0.25f)
        {
            Explode(prev, interceptedMidAir: false);
            return;
        }

        if (dist > 0.01f && Physics.Raycast(prev, step / dist, out RaycastHit hit, dist + 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<EnemyAttackHelicopter>() == null && hit.collider.gameObject != gameObject)
            {
                Explode(hit.point, interceptedMidAir: false);
                return;
            }
        }

        transform.position = prev + step;
    }

    private void Explode(Vector3 pos, bool interceptedMidAir)
    {
        if (exploded) return;
        exploded = true;

        TacticalVfxBank.SpawnRocketExplosion(pos, interceptedMidAir ? 2.25f : 1.85f);
        AudioClip blast = TacticalAudioBank.GetRocketExplodeClip();
        if (blast != null) AudioSource.PlayClipAtPoint(blast, pos, 0.92f);

        if (!interceptedMidAir && playerTarget != null)
        {
            float d = Vector3.Distance(pos, playerTarget.position + Vector3.up * 1.0f);
            if (d < 26f) PlayerCameraRig.AddCameraShake(Mathf.Clamp01(1f - d / 26f) * 1.15f);
            if (d < 6.5f)
            {
                float dmg = Mathf.Lerp(38f, 10f, d / 6.5f);
                ArenaMatchManager.Instance?.ApplyLocalDamageFromBot("KOBRA-01 RAKETA", dmg, false, pos);
            }
        }
        Destroy(gameObject);
    }
}
