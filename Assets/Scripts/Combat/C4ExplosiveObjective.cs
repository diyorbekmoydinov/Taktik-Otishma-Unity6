using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Call of Duty uslubidagi [E] bilan C4 portlovchi o'rnatish va taymer bilan portlatish tizimi:
/// - O'yinchi yaqinlashib [E] ni 1.15 soniya bosib tursa, nishonga 3D C4 paketi yopishtiriladi
/// - 7.0 soniya davomida tobora tezlashuvchi qizil signal va beep ovozi chiqadi — o'yinchi xavfsiz masofaga qochadi
/// - 0.0 s da 3-bosqichli ulkan portlash, yer titrashi, dushmanlarni yo'q qilish va OnDetonated hodisasi ishga tushadi!
/// </summary>
public class C4ExplosiveObjective : MonoBehaviour
{
    public static readonly List<C4ExplosiveObjective> ActiveC4Targets = new List<C4ExplosiveObjective>(8);
    private static readonly Collider[] BlastBuf = new Collider[64];

    public string ObjectiveLabel { get; private set; } = "C4 PORTLATISH";
    public bool IsPlanted { get; private set; }
    public bool IsDetonated { get; private set; }
    public float CountdownRemaining => countdownTimer;
    public Action OnDetonated;

    private Transform playerTarget;
    private GameObject destroyTargetObj;
    private GameObject beaconVisual;
    private GameObject plantedC4Obj;
    private Light ledLight;
    private AudioSource beepAudio;

    private float plantProgress;
    private float countdownTimer;
    private float beepTimer;
    private const float PlantDuration = 1.15f;
    private const float FuseSeconds = 7.0f;

    private static Texture2D solidTex;
    private static GUIStyle promptStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveC4Targets.Clear();
        solidTex = null;
        promptStyle = null;
    }

    void OnEnable()
    {
        if (!ActiveC4Targets.Contains(this)) ActiveC4Targets.Add(this);
    }

    void OnDisable()
    {
        ActiveC4Targets.Remove(this);
    }

    public static C4ExplosiveObjective Spawn(
        Transform parent,
        string name,
        string label,
        Vector3 worldPos,
        Transform playerTr,
        GameObject targetToDestroy = null,
        Action onDetonated = null)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = worldPos;

        C4ExplosiveObjective c4 = go.AddComponent<C4ExplosiveObjective>();
        c4.Initialize(label, playerTr, targetToDestroy, onDetonated);
        return c4;
    }

    private void Initialize(string label, Transform playerTr, GameObject targetToDestroy, Action onDetonated)
    {
        ObjectiveLabel = label;
        playerTarget = playerTr;
        destroyTargetObj = targetToDestroy;
        OnDetonated = onDetonated;

        beepAudio = gameObject.AddComponent<AudioSource>();
        beepAudio.playOnAwake = false;
        beepAudio.spatialBlend = 0.72f;
        beepAudio.minDistance = 8f;
        beepAudio.maxDistance = 65f;
        beepAudio.rolloffMode = AudioRolloffMode.Linear;

        // C4 qo'yish nuqtasi uchun yorqin nishon silueti (o'rnatilguncha ko'rinib turadi):
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material holoMat = new Material(sh) { color = new Color(1.0f, 0.56f, 0.08f) };
        holoMat.EnableKeyword("_EMISSION");
        if (holoMat.HasProperty("_EmissionColor")) holoMat.SetColor("_EmissionColor", new Color(1.0f, 0.50f, 0.06f) * 3.8f);

        beaconVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        beaconVisual.name = "C4_PlantMarker";
        Destroy(beaconVisual.GetComponent<Collider>());
        beaconVisual.transform.SetParent(transform, false);
        beaconVisual.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        beaconVisual.transform.localScale = new Vector3(0.42f, 0.24f, 0.16f);
        Renderer r = beaconVisual.GetComponent<Renderer>();
        r.sharedMaterial = holoMat;
        r.shadowCastingMode = ShadowCastingMode.Off;

        Light markerLight = beaconVisual.AddComponent<Light>();
        markerLight.type = LightType.Point;
        markerLight.color = new Color(1.0f, 0.52f, 0.08f);
        markerLight.range = 6.5f;
        markerLight.intensity = 6f;
        markerLight.shadows = LightShadows.None;
    }

    void Update()
    {
        if (IsDetonated) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsOverlayOpen)) return;

        if (playerTarget == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) playerTarget = pm.transform;
        }

        if (!IsPlanted)
        {
            if (beaconVisual != null)
            {
                beaconVisual.transform.Rotate(Vector3.up, 72f * dt, Space.Self);
                beaconVisual.transform.localPosition = new Vector3(0f, 1.05f + Mathf.Sin(Time.time * 3.5f) * 0.08f, 0f);
            }

            bool inRange = playerTarget != null && (playerTarget.position - transform.position).sqrMagnitude <= 4.0f * 4.0f;
            bool inVehicle = FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying;
            Keyboard kb = Keyboard.current;

            if (inRange && !inVehicle && kb != null && kb.eKey.isPressed)
            {
                plantProgress += dt / PlantDuration;
                if (plantProgress >= 1f)
                {
                    CompletePlant();
                }
            }
            else
            {
                plantProgress = Mathf.Max(0f, plantProgress - dt * 1.4f);
            }
            return;
        }

        // O'rnatilgan C4 taymeri va tezlashuvchi signal:
        countdownTimer -= dt;
        beepTimer -= dt;
        float urgency = 1f - Mathf.Clamp01(countdownTimer / FuseSeconds);
        if (beepTimer <= 0f)
        {
            beepTimer = Mathf.Lerp(0.62f, 0.11f, urgency);
            if (beepAudio != null)
            {
                AudioClip beep = TacticalAudioBank.GetMissileWarningBeepClip() ?? TacticalAudioBank.GetTerminalHackClip();
                if (beep != null)
                {
                    beepAudio.pitch = Mathf.Lerp(1.0f, 1.65f, urgency);
                    beepAudio.PlayOneShot(beep, 0.85f);
                }
            }
            if (ledLight != null) ledLight.intensity = 12f;
        }
        else if (ledLight != null)
        {
            ledLight.intensity = Mathf.MoveTowards(ledLight.intensity, 1.0f, dt * 32f);
        }

        if (countdownTimer <= 0f)
        {
            Detonate();
        }
    }

    private void CompletePlant()
    {
        IsPlanted = true;
        plantProgress = 1f;
        countdownTimer = FuseSeconds;
        beepTimer = 0f;

        if (beaconVisual != null) beaconVisual.SetActive(false);

        // 3D C4 paketi + miltillovchi qizil chiroq:
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material c4Mat = new Material(sh) { color = new Color(0.26f, 0.30f, 0.22f) };
        Material padMat = new Material(sh) { color = new Color(0.10f, 0.11f, 0.12f) };
        Material ledMat = new Material(sh) { color = new Color(1.0f, 0.12f, 0.08f) };
        ledMat.EnableKeyword("_EMISSION");
        if (ledMat.HasProperty("_EmissionColor")) ledMat.SetColor("_EmissionColor", new Color(1.0f, 0.12f, 0.08f) * 6f);

        plantedC4Obj = new GameObject("Planted_C4_Charge");
        plantedC4Obj.transform.SetParent(transform, false);
        plantedC4Obj.transform.localPosition = new Vector3(0f, 0.95f, 0f);

        GameObject brick = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(brick.GetComponent<Collider>());
        brick.transform.SetParent(plantedC4Obj.transform, false);
        brick.transform.localScale = new Vector3(0.36f, 0.18f, 0.14f);
        brick.GetComponent<Renderer>().sharedMaterial = c4Mat;

        GameObject keypad = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(keypad.GetComponent<Collider>());
        keypad.transform.SetParent(plantedC4Obj.transform, false);
        keypad.transform.localPosition = new Vector3(0f, 0.02f, 0.075f);
        keypad.transform.localScale = new Vector3(0.18f, 0.12f, 0.03f);
        keypad.GetComponent<Renderer>().sharedMaterial = padMat;

        GameObject led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(led.GetComponent<Collider>());
        led.transform.SetParent(plantedC4Obj.transform, false);
        led.transform.localPosition = new Vector3(0.06f, 0.05f, 0.095f);
        led.transform.localScale = Vector3.one * 0.045f;
        led.GetComponent<Renderer>().sharedMaterial = ledMat;

        ledLight = led.AddComponent<Light>();
        ledLight.type = LightType.Point;
        ledLight.color = new Color(1.0f, 0.15f, 0.08f);
        ledLight.range = 6.0f;
        ledLight.intensity = 10f;
        ledLight.shadows = LightShadows.None;

        if (beepAudio != null)
        {
            AudioClip armSfx = TacticalAudioBank.GetTerminalHackClip();
            if (armSfx != null) beepAudio.PlayOneShot(armSfx, 0.92f);
        }
    }

    private void Detonate()
    {
        if (IsDetonated) return;
        IsDetonated = true;

        Vector3 center = transform.position + Vector3.up * 1.1f;
        TacticalVfxBank.SpawnRocketExplosion(center, 3.6f);
        TacticalVfxBank.SpawnRocketExplosion(center + Vector3.right * 2.5f + Vector3.up * 0.8f, 2.8f);
        TacticalVfxBank.SpawnRocketExplosion(center - Vector3.right * 2.5f + Vector3.up * 0.6f, 2.6f);
        CreatureShockwaveRing.Spawn(transform.position, new Color(1.0f, 0.45f, 0.10f), 14.5f);
        CinematicAtmosphereController.TriggerExplosionPunch(1.4f);

        AudioClip blast = TacticalAudioBank.GetRocketExplodeClip();
        if (blast != null) AudioSource.PlayClipAtPoint(blast, center, 1.0f);

        Camera cam = Camera.main;
        if (cam != null)
        {
            float d = Vector3.Distance(center, cam.transform.position);
            if (d < 55f) PlayerCameraRig.AddCameraShake(Mathf.Clamp01(1f - d / 55f) * 1.75f);
        }

        // 16 m radiusdagi barcha dushmanlarni va bochkalarni yo'q qilish:
        const float blastRadius = 16.0f;
        int count = Physics.OverlapSphereNonAlloc(center, blastRadius, BlastBuf, ~0, QueryTriggerInteraction.Ignore);
        HashSet<object> dedup = new HashSet<object>();
        for (int i = 0; i < count; i++)
        {
            Collider c = BlastBuf[i];
            if (c == null) continue;
            Vector3 closest = c.ClosestPoint(center);
            float dist = Vector3.Distance(center, closest);
            float falloff = Mathf.Clamp(1f - dist / blastRadius, 0.35f, 1.0f);
            Vector3 dir = (closest - center).sqrMagnitude > 0.001f ? (closest - center).normalized : Vector3.up;

            ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
            if (bot != null && !bot.IsDead && dedup.Add(bot))
            {
                bot.ApplyDamage(420f * falloff, false, closest, -dir, dir, 28f * falloff);
                continue;
            }
            LabMonsterAgent mon = c.GetComponentInParent<LabMonsterAgent>();
            if (mon != null && !mon.IsDead && dedup.Add(mon))
            {
                mon.ApplyDamage(480f * falloff, false, closest, -dir);
                continue;
            }
            IDamageable idmg = c.GetComponent<IDamageable>() ?? c.GetComponentInParent<IDamageable>();
            if (idmg != null && dedup.Add(idmg))
            {
                idmg.TakeDamage(420f * falloff, closest, -dir);
            }
        }

        if (playerTarget != null)
        {
            float pDist = Vector3.Distance(center, playerTarget.position + Vector3.up);
            if (pDist < 7.5f)
            {
                ArenaMatchManager.Instance?.ApplyLocalDamageFromBot("C4 PORTLASH", Mathf.Lerp(65f, 12f, pDist / 7.5f), false, center);
            }
        }

        if (plantedC4Obj != null) Destroy(plantedC4Obj);
        if (destroyTargetObj != null) destroyTargetObj.SetActive(false);

        OnDetonated?.Invoke();
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || IsDetonated) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsLocalDead || mgr.IsOverlayOpen)) return;

        if (solidTex == null)
        {
            solidTex = new Texture2D(1, 1);
            solidTex.SetPixel(0, 0, Color.white);
            solidTex.Apply();
        }
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        if (IsPlanted)
        {
            float w = 260f;
            float h = 34f;
            float x = (Screen.width - w) * 0.5f;
            float y = 108f;
            GUI.color = new Color(0.18f, 0.03f, 0.02f, 0.88f);
            GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
            GUI.color = new Color(1.0f, 0.25f, 0.12f, 0.96f);
            GUI.DrawTexture(new Rect(x, y, 4f, h), solidTex);
            GUI.color = Color.white;
            promptStyle.normal.textColor = new Color(1.0f, 0.85f, 0.35f);
            GUI.Label(new Rect(x, y, w, h), $"C4 PORTLASH: {countdownTimer:0.0} s — QOCHING!", promptStyle);
            return;
        }

        if (playerTarget != null && (playerTarget.position - transform.position).sqrMagnitude <= 4.0f * 4.0f)
        {
            float w = 290f;
            float h = plantProgress > 0.01f ? 44f : 32f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height * 0.62f;

            GUI.color = new Color(0.04f, 0.07f, 0.12f, 0.86f);
            GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
            GUI.color = new Color(1.0f, 0.58f, 0.12f, 0.96f);
            GUI.DrawTexture(new Rect(x, y, 4f, h), solidTex);

            GUI.color = Color.white;
            promptStyle.normal.textColor = new Color(1.0f, 0.88f, 0.42f);
            GUI.Label(new Rect(x, y + 2f, w, 24f), $"[E] USHLAB TURING — {ObjectiveLabel}", promptStyle);

            if (plantProgress > 0.01f)
            {
                GUI.color = new Color(0.16f, 0.20f, 0.26f, 0.9f);
                GUI.DrawTexture(new Rect(x + 12f, y + 30f, w - 24f, 8f), solidTex);
                GUI.color = new Color(1.0f, 0.48f, 0.10f, 0.98f);
                GUI.DrawTexture(new Rect(x + 12f, y + 30f, (w - 24f) * Mathf.Clamp01(plantProgress), 8f), solidTex);
                GUI.color = Color.white;
            }
        }
    }
}
