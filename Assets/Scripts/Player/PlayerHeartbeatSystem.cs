using UnityEngine;

/// <summary>
/// Qahramonning charchoq (Stamina), nafas olish va mahluqlar hujumida / ko'p yugurganda
/// tezlashadigan yurak urishi (lub-DUB Audio + ekran cheti qizil puls + BPM indikatori) tizimi.
/// </summary>
public class PlayerHeartbeatSystem : MonoBehaviour
{
    private static AudioClip heartbeatClip;
    private static AudioClip heavyBreathClip;
    private static Texture2D solidTex;
    private static GUIStyle labelStyle;

    private PlayerMovement playerMovement;
    private AudioSource heartAudio;
    private AudioSource breathAudio;

    private float stamina = 100f;
    private float currentBpm = 70f;
    private float beatTimer;
    private float pulseFlash;
    private float breathTimer;
    private float traumaTimer;
    private float prevHp = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        heartbeatClip = null;
        heavyBreathClip = null;
        solidTex = null;
        labelStyle = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<PlayerHeartbeatSystem>() != null) return;
        GameObject go = new GameObject("PlayerHeartbeatSystem");
        go.AddComponent<PlayerHeartbeatSystem>();
    }

    void Awake()
    {
        heartAudio = gameObject.AddComponent<AudioSource>();
        heartAudio.spatialBlend = 0f;
        heartAudio.playOnAwake = false;

        breathAudio = gameObject.AddComponent<AudioSource>();
        breathAudio.spatialBlend = 0f;
        breathAudio.playOnAwake = false;

        EnsureClips();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (ArenaMatchManager.Instance != null &&
            (ArenaMatchManager.Instance.IsPaused || ArenaMatchManager.Instance.IsLocalDead || ArenaMatchManager.Instance.IsOverlayOpen))
        {
            return;
        }

        if (playerMovement == null)
        {
            playerMovement = FindAnyObjectByType<PlayerMovement>();
            return;
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        bool inVehicle = (FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying) ||
                         (mgr != null && mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle);
        if (inVehicle)
        {
            stamina = Mathf.Min(100f, stamina + 24f * dt);
            playerMovement.SpeedMultiplier = 1.0f;
            return;
        }

        // 1. Yugurish charchog'i (Stamina):
        if (playerMovement.IsTacSprinting)
        {
            stamina = Mathf.Max(0f, stamina - 18f * dt);
        }
        else if (playerMovement.IsSprinting || playerMovement.IsSliding)
        {
            stamina = Mathf.Max(0f, stamina - 10.5f * dt);
        }
        else
        {
            float regenRate = playerMovement.IsMoving ? 14f : 23f;
            stamina = Mathf.Min(100f, stamina + regenRate * dt);
        }

        // Juda charchaganda yengil sekinlashuv va og'ir nafas olish:
        playerMovement.SpeedMultiplier = stamina < 12f ? 0.78f : 1.0f;

        if (stamina < 30f)
        {
            breathTimer -= dt;
            if (breathTimer <= 0f)
            {
                breathTimer = Mathf.Lerp(1.05f, 1.65f, stamina / 30f);
                if (breathAudio != null && heavyBreathClip != null)
                {
                    breathAudio.pitch = Random.Range(0.95f, 1.06f);
                    breathAudio.PlayOneShot(heavyBreathClip, Mathf.Lerp(0.55f, 0.22f, stamina / 30f));
                }
            }
        }
        else
        {
            breathTimer = 0f;
        }

        // 2. Mahluqlar yaqinligi va jarohat / talash holati:
        float hpRatio = 1f;
        if (ArenaMatchManager.Instance != null)
        {
            PlayerRecord rec = ArenaMatchManager.Instance.GetLocalRecord();
            if (rec != null)
            {
                hpRatio = Mathf.Clamp01(rec.Health / Mathf.Max(1f, ArenaMatchManager.Instance.maxHealth));
                if (prevHp > 0f && rec.Health < prevHp - 1.5f)
                {
                    traumaTimer = 5.2f;
                    pulseFlash = 1.0f;
                }
                prevHp = rec.Health;
            }
        }

        if (traumaTimer > 0f) traumaTimer = Mathf.Max(0f, traumaTimer - dt);

        int closeMonsters = 0;
        Vector3 pPos = playerMovement.transform.position;
        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || !m.IsAwake || m.IsDead || !m.gameObject.activeInHierarchy) continue;
            if ((m.transform.position - pPos).sqrMagnitude <= 11f * 11f)
            {
                closeMonsters++;
            }
        }

        // 3. Yurak urish tezligi (BPM): 68 -> 184 BPM
        float fatigueStress = Mathf.Clamp01((100f - stamina) / 90f);
        float monsterStress = Mathf.Clamp01(closeMonsters * 0.45f);
        float traumaStress = Mathf.Clamp01(traumaTimer / 4.5f);
        float lowHpStress = hpRatio < 0.55f ? Mathf.Clamp01((0.55f - hpRatio) / 0.45f) : 0f;

        float targetBpm = 68f
            + fatigueStress * 52f
            + monsterStress * 40f
            + traumaStress * 48f
            + lowHpStress * 36f;
        targetBpm = Mathf.Clamp(targetBpm, 68f, 184f);

        currentBpm = Mathf.Lerp(currentBpm, targetBpm, dt * (targetBpm > currentBpm ? 3.2f : 1.4f));

        // 4. Yurak urishi (lub-DUB) ritmi:
        float beatInterval = 60f / Mathf.Max(60f, currentBpm);
        beatTimer -= dt;
        if (beatTimer <= 0f)
        {
            beatTimer = beatInterval;
            if (currentBpm >= 102f || traumaTimer > 0f)
            {
                pulseFlash = Mathf.Max(pulseFlash, Mathf.Clamp01((currentBpm - 95f) / 80f));
                if (heartAudio != null && heartbeatClip != null)
                {
                    float vol = Mathf.Clamp01((currentBpm - 98f) / 76f) * 0.92f;
                    heartAudio.pitch = Mathf.Lerp(0.95f, 1.24f, (currentBpm - 100f) / 84f);
                    heartAudio.PlayOneShot(heartbeatClip, Mathf.Max(0.18f, vol));
                }
            }
        }

        if (pulseFlash > 0f) pulseFlash = Mathf.MoveTowards(pulseFlash, 0f, dt * 3.4f);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || playerMovement == null) return;
        if (ArenaMatchManager.Instance != null &&
            (ArenaMatchManager.Instance.IsPaused || ArenaMatchManager.Instance.IsLocalDead || ArenaMatchManager.Instance.IsOverlayOpen))
        {
            return;
        }

        if (solidTex == null)
        {
            solidTex = new Texture2D(1, 1);
            solidTex.SetPixel(0, 0, Color.white);
            solidTex.Apply();
        }
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
        }

        // Ekran chetlarida yurak urishi / qon pulsatsiyasi:
        if (pulseFlash > 0.02f && (currentBpm >= 118f || traumaTimer > 0f))
        {
            float alpha = pulseFlash * (traumaTimer > 0f ? 0.56f : 0.25f);
            GUI.color = new Color(0.88f, 0.04f, 0.04f, alpha);
            float border = traumaTimer > 0f ? 42f : 28f;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, border), solidTex);
            GUI.DrawTexture(new Rect(0f, Screen.height - border, Screen.width, border), solidTex);
            GUI.DrawTexture(new Rect(0f, border, border, Screen.height - border * 2f), solidTex);
            GUI.DrawTexture(new Rect(Screen.width - border, border, border, Screen.height - border * 2f), solidTex);
        }
        GUI.color = Color.white;
    }

    private static void EnsureClips()
    {
        if (heartbeatClip == null)
        {
            const int sr = 44100;
            const float dur = 0.42f;
            int n = Mathf.RoundToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                // Birinchi zarba (lub: t=0.00..0.11) + ikkinchi zarba (DUB: t=0.14..0.28):
                float thump1 = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(68f, 38f, Mathf.Min(1f, t / 0.11f)) * t) * Mathf.Exp(-t * 28f);
                float t2 = t - 0.15f;
                float thump2 = t2 >= 0f
                    ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(78f, 42f, Mathf.Min(1f, t2 / 0.13f)) * t2) * Mathf.Exp(-t2 * 24f) * 1.15f
                    : 0f;
                data[i] = Mathf.Clamp((thump1 + thump2) * 0.95f, -1f, 1f);
            }
            heartbeatClip = AudioClip.Create("Player_HeartbeatLubDub", n, 1, sr, false);
            heartbeatClip.SetData(data, 0);
        }

        if (heavyBreathClip == null)
        {
            const int sr = 44100;
            const float dur = 0.68f;
            int n = Mathf.RoundToInt(sr * dur);
            float[] data = new float[n];
            System.Random rng = new System.Random(5519);
            float lp = 0f;
            float bp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.14f);
                bp = Mathf.Lerp(bp, white - lp, 0.22f);
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-Mathf.Max(0f, u - 0.35f) * 2.5f);
                data[i] = Mathf.Clamp((lp * 0.55f + bp * 0.85f) * env * 0.72f, -1f, 1f);
            }
            heavyBreathClip = AudioClip.Create("Player_HeavyBreath", n, 1, sr, false);
            heavyBreathClip.SetData(data, 0);
        }
    }
}
