using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// 4-BOSQICH: TUNGI MAXFIY OPERATSIYA (Stealth + NVG [N] + 2 Aloqa Terminali + C4 Sabotaj + 45s Qochish):
/// - Tungi oy yoritish muhiti va [N] bilan Tungi Ko'rish Ko'zoynagi (Night Vision)
/// - Glushitelli ACR + Snayper + Pistolet bilan maxfiy yurish
/// - Barcha missiya obyektlari bitta root ostida yig'iladi va chiqishda toza o'chiriladi
/// </summary>
public class NightStealthMissionController : MonoBehaviour
{
    public enum StealthStage
    {
        None = 0,
        DisableCommNodes = 1,
        PlantRadarC4 = 2,
        EscapeCountdown = 3,
        Complete = 4
    }

    public bool IsMissionActive { get; private set; }
    public bool IsMissionComplete { get; private set; }
    public bool IsNightVisionOn { get; private set; }
    public bool AlarmTriggered { get; private set; }
    public StealthStage Stage { get; private set; } = StealthStage.None;
    public int TerminalsDisabled { get; private set; }
    public float EscapeCountdown { get; private set; } = 45f;
    public Vector3 CurrentCheckpointPos => new Vector3(0f, 0.08f, -38f);
    public float CurrentCheckpointYaw => 0f;

    private ArenaMatchManager matchManager;
    private Transform playerTransform;
    private Camera playerCamera;

    private GameObject missionRoot;
    private readonly List<GameObject> spawnedExtras = new List<GameObject>(16);
    private readonly List<Material> runtimeMats = new List<Material>(8);
    private readonly List<FlyingCombatDrone> activeDrones = new List<FlyingCombatDrone>(4);
    private readonly Light[] warningLights = new Light[4];

    private Transform termWestPos;
    private Transform termEastPos;
    private bool termWestDone;
    private bool termEastDone;
    private Renderer termWestLed;
    private Renderer termEastLed;

    private Transform radarC4Tr;
    private Renderer radarLed;
    private GameObject extractBeamObj;
    private Light extractLight;
    private readonly Vector3 extractPos = new Vector3(0f, 0.02f, -38f);

    private Light[] cachedSceneLights;
    private readonly List<Light> disabledSceneLights = new List<Light>(32);

    private Texture2D solidTex;
    private GUIStyle pillStyle;
    private GUIStyle promptStyle;
    private GUIStyle bigStyle;
    private GUIStyle btnStyle;

    private string nearbyPrompt = string.Empty;
    private float alarmFlashPhase;
    private int actionPending; // 1 = WestTerm, 2 = EastTerm, 3 = RadarC4

    public void StartMission(ArenaMatchManager mgr, Transform playerTr, Camera cam)
    {
        TeardownMission();
        matchManager = mgr;
        playerTransform = playerTr;
        playerCamera = cam != null ? cam : Camera.main;

        IsMissionActive = true;
        IsMissionComplete = false;
        IsNightVisionOn = false;
        AlarmTriggered = false;
        Stage = StealthStage.DisableCommNodes;
        TerminalsDisabled = 0;
        termWestDone = false;
        termEastDone = false;
        EscapeCountdown = 45f;
        nearbyPrompt = string.Empty;

        ApplyNightAtmosphere(false);
        BuildMissionGeometry();
        SpawnStealthGuards();

        if (matchManager != null && matchManager.localMovement != null)
        {
            matchManager.localMovement.TeleportTo(new Vector3(0f, 0.08f, -38f), 0f);
        }

        if (matchManager != null && matchManager.fpsWeapon != null)
        {
            matchManager.fpsWeapon.ReinitializeLoadout();
            matchManager.fpsWeapon.GiveWeaponToPlayer(WeaponId.ACR);
            matchManager.fpsWeapon.GiveWeaponToPlayer(WeaponId.SniperRifle);
            matchManager.fpsWeapon.GiveWeaponToPlayer(WeaponId.TacticalPistol);
            matchManager.fpsWeapon.SelectSlot(0);
        }

        GameSettingsAndSave.UnlockStage(4);
    }

    public void TeardownMission()
    {
        IsMissionActive = false;
        IsMissionComplete = false;
        IsNightVisionOn = false;
        Stage = StealthStage.None;

        for (int i = 0; i < disabledSceneLights.Count; i++)
        {
            if (disabledSceneLights[i] != null) disabledSceneLights[i].enabled = true;
        }
        disabledSceneLights.Clear();
        cachedSceneLights = null;

        for (int i = 0; i < activeDrones.Count; i++)
        {
            if (activeDrones[i] != null) Destroy(activeDrones[i].gameObject);
        }
        activeDrones.Clear();

        for (int i = 0; i < spawnedExtras.Count; i++)
        {
            if (spawnedExtras[i] != null) Destroy(spawnedExtras[i]);
        }
        spawnedExtras.Clear();

        if (missionRoot != null)
        {
            Destroy(missionRoot);
            missionRoot = null;
        }

        for (int i = 0; i < runtimeMats.Count; i++)
        {
            if (runtimeMats[i] != null) Destroy(runtimeMats[i]);
        }
        runtimeMats.Clear();

        if (playerCamera != null)
        {
            TronEnvironmentBuilder.ApplyTronAtmosphereAndLighting(playerCamera);
        }
    }

    void OnDestroy()
    {
        if (solidTex != null) Destroy(solidTex);
    }

    private void ApplyNightAtmosphere(bool nvgOn)
    {
        if (cachedSceneLights == null)
        {
            cachedSceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            disabledSceneLights.Clear();
            for (int i = 0; i < cachedSceneLights.Length; i++)
            {
                Light l = cachedSceneLights[i];
                if (l == null || !l.enabled) continue;
                if (missionRoot != null && l.transform.IsChildOf(missionRoot.transform)) continue;
                if (l.type == LightType.Directional || (l.type == LightType.Point && l.range >= 14f))
                {
                    l.enabled = false;
                    disabledSceneLights.Add(l);
                }
            }
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        if (nvgOn)
        {
            RenderSettings.fogColor = new Color(0.06f, 0.22f, 0.10f);
            RenderSettings.fogDensity = 0.006f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.28f, 0.72f, 0.36f);
            if (playerCamera != null) playerCamera.backgroundColor = new Color(0.05f, 0.16f, 0.08f);
        }
        else
        {
            RenderSettings.fogColor = new Color(0.03f, 0.05f, 0.10f);
            RenderSettings.fogDensity = 0.011f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.11f, 0.14f, 0.22f);
            if (playerCamera != null) playerCamera.backgroundColor = new Color(0.02f, 0.04f, 0.09f);
        }
    }

    private void BuildMissionGeometry()
    {
        missionRoot = new GameObject("NightStealth_Root");
        Transform rt = missionRoot.transform;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material cyanMat = CreateEmissiveMat(lit, new Color(0.15f, 0.85f, 1.0f), new Color(0.25f, 1.5f, 1.8f));
        Material greenMat = CreateEmissiveMat(lit, new Color(0.22f, 0.95f, 0.42f), new Color(0.35f, 1.6f, 0.65f));
        Material redMat = CreateEmissiveMat(lit, new Color(1.0f, 0.20f, 0.18f), new Color(1.8f, 0.25f, 0.20f));

        // 1. Aloqa Terminallari (Chap va O'ng xonalar):
        termWestPos = CreateTerminalNode(rt, "CommNode_West", new Vector3(-28f, 0f, 3.8f), cyanMat, out termWestLed);
        termEastPos = CreateTerminalNode(rt, "CommNode_East", new Vector3(28f, 0f, 3.8f), cyanMat, out termEastLed);

        // 2. Markaziy Ko'prikdagi Radar Generatori (2.4m balandlikdagi Overpass ustida):
        radarC4Tr = CreateTerminalNode(rt, "RadarC4_Target", new Vector3(0f, 2.4f, 14f), redMat, out radarLed);

        // 3. Kichik ogohlantirish chiroqlari (signalizatsiya yoqilganda miltillaydi):
        Vector3[] warnSpots =
        {
            new Vector3(-12f, 4.2f, 0f),
            new Vector3(12f, 4.2f, 0f),
            new Vector3(0f, 4.5f, 24f),
            new Vector3(0f, 4.2f, -24f)
        };
        for (int i = 0; i < warnSpots.Length; i++)
        {
            GameObject lg = new GameObject("NightWarnLight_" + i);
            lg.transform.SetParent(rt, false);
            lg.transform.position = warnSpots[i];
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.18f, 0.14f);
            l.range = 16f;
            l.intensity = 10f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            warningLights[i] = l;
        }

        // 4. Qochish nuqtasi (Extraction nur ustuni):
        extractBeamObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        extractBeamObj.name = "Stealth_ExtractBeam";
        extractBeamObj.layer = 2;
        extractBeamObj.transform.SetParent(rt, false);
        extractBeamObj.transform.position = extractPos + Vector3.up * 12f;
        extractBeamObj.transform.localScale = new Vector3(1.8f, 12f, 1.8f);
        Destroy(extractBeamObj.GetComponent<Collider>());
        Renderer er = extractBeamObj.GetComponent<Renderer>();
        if (er != null)
        {
            er.sharedMaterial = greenMat;
            er.shadowCastingMode = ShadowCastingMode.Off;
        }
        extractBeamObj.SetActive(false);

        GameObject el = new GameObject("StealthExtractLight");
        el.transform.SetParent(rt, false);
        el.transform.position = extractPos + Vector3.up * 2.5f;
        extractLight = el.AddComponent<Light>();
        extractLight.type = LightType.Point;
        extractLight.color = new Color(0.25f, 0.96f, 0.45f);
        extractLight.range = 18f;
        extractLight.intensity = 14f;
        extractLight.shadows = LightShadows.None;
        extractLight.enabled = false;

        // Xavfsizlik o'q-dori qutisi (boshlanish yonida):
        GameObject crateObj = new GameObject("Stealth_StartAmmo");
        crateObj.transform.SetParent(rt, false);
        crateObj.transform.position = new Vector3(3.2f, 0.35f, -34f);
        AmmoSupplyCrate crate = crateObj.AddComponent<AmmoSupplyCrate>();
        crate.rifleRounds = 60;
        crate.shotgunShells = 12;
        GameObject boxVis = GameObject.CreatePrimitive(PrimitiveType.Cube);
        boxVis.transform.SetParent(crateObj.transform, false);
        boxVis.transform.localScale = new Vector3(0.85f, 0.55f, 0.55f);
        Renderer br = boxVis.GetComponent<Renderer>();
        if (br != null) br.sharedMaterial = CreateEmissiveMat(lit, new Color(0.22f, 0.32f, 0.20f), new Color(0.08f, 0.22f, 0.08f));
        crate.ammoVisualTop = boxVis;
    }

    private Transform CreateTerminalNode(Transform parent, string name, Vector3 pos, Material ledMat, out Renderer ledOut)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;

        GameObject prefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-computer-terminal", "CityProps/PH/metal_office_desk/metal_office_desk_1k");
        if (prefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(root.transform, "TermProp", prefab, 1.5f, Vector3.zero, 0f, worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        else
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(root.transform, false);
            cube.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            cube.transform.localScale = new Vector3(1.1f, 1.3f, 0.7f);
        }

        GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        beacon.name = "NodeBeacon";
        beacon.layer = 2;
        beacon.transform.SetParent(root.transform, false);
        beacon.transform.localPosition = new Vector3(0f, 1.75f, 0f);
        beacon.transform.localScale = Vector3.one * 0.32f;
        Destroy(beacon.GetComponent<Collider>());
        ledOut = beacon.GetComponent<Renderer>();
        if (ledOut != null)
        {
            ledOut.sharedMaterial = ledMat;
            ledOut.shadowCastingMode = ShadowCastingMode.Off;
        }
        return root.transform;
    }

    private void SpawnStealthGuards()
    {
        if (matchManager == null) return;

        // 2 Snayper (Ko'prik va Shimoliy sektor):
        SpawnGuard("TUN_Snayper_1", new Vector3(-3.5f, 2.48f, 14f), 180f, ArenaBotAgent.BotCombatClass.Sniper, 18f);
        SpawnGuard("TUN_Snayper_2", new Vector3(0f, 0.08f, 38.8f), 180f, ArenaBotAgent.BotCombatClass.Sniper, 16f);

        // 2 Og'ir qo'riqchi (Terminallar yonida):
        SpawnGuard("TUN_Og'ir_W", new Vector3(-28f, 0.08f, 1.8f), 175f, ArenaBotAgent.BotCombatClass.Heavy, 10f);
        SpawnGuard("TUN_Og'ir_E", new Vector3(28f, 0.08f, 1.8f), 185f, ArenaBotAgent.BotCombatClass.Heavy, 10f);

        // 4 Tashqi tungi patrul:
        SpawnGuard("TUN_Patrul_1", new Vector3(-16f, 0.08f, -12f), 150f, ArenaBotAgent.BotCombatClass.Assault, 14f);
        SpawnGuard("TUN_Patrul_2", new Vector3(16f, 0.08f, -12f), 210f, ArenaBotAgent.BotCombatClass.Assault, 14f);
        SpawnGuard("TUN_Patrul_3", new Vector3(-14f, 0.08f, 22f), 160f, ArenaBotAgent.BotCombatClass.Assault, 15f);
        SpawnGuard("TUN_Patrul_4", new Vector3(14f, 0.08f, 22f), 200f, ArenaBotAgent.BotCombatClass.Assault, 15f);
    }

    private void SpawnGuard(string name, Vector3 pos, float yaw, ArenaBotAgent.BotCombatClass cls, float guardRadius)
    {
        GameObject go = new GameObject(name);
        ArenaBotAgent bot = go.AddComponent<ArenaBotAgent>();
        bot.Initialize(name, pos, yaw, playerTransform);
        bot.NoRespawn = true;
        bot.ConfigureCombatClass(cls);
        bot.ConfigureCampaignBot(pos, guardRadius, 22f, bot.MaxHealth, bot.CurrentShield, false);
        matchManager.Bots.Add(bot);
    }

    public bool TryGetObjectiveWorldPos(out Vector3 pos)
    {
        if (!IsMissionActive || IsMissionComplete)
        {
            pos = Vector3.zero;
            return false;
        }
        if (Stage == StealthStage.DisableCommNodes)
        {
            if (!termWestDone && termWestPos != null)
            {
                if (!termEastDone && termEastPos != null && playerTransform != null &&
                    (playerTransform.position - termEastPos.position).sqrMagnitude < (playerTransform.position - termWestPos.position).sqrMagnitude)
                {
                    pos = termEastPos.position + Vector3.up * 1.8f;
                    return true;
                }
                pos = termWestPos.position + Vector3.up * 1.8f;
                return true;
            }
            if (!termEastDone && termEastPos != null)
            {
                pos = termEastPos.position + Vector3.up * 1.8f;
                return true;
            }
        }
        else if (Stage == StealthStage.PlantRadarC4 && radarC4Tr != null)
        {
            pos = radarC4Tr.position + Vector3.up * 1.8f;
            return true;
        }
        else if (Stage == StealthStage.EscapeCountdown)
        {
            pos = extractPos + Vector3.up * 1.8f;
            return true;
        }
        pos = Vector3.zero;
        return false;
    }

    public void NotifyBotKilled(string botName)
    {
        if (!IsMissionActive) return;
        // Maxfiy hujum bo'lmasa va oxirgi bosqichga o'tgan bo'lsa qo'shimcha holat tekshiriladi
    }

    void Update()
    {
        if (!IsMissionActive || matchManager == null || matchManager.IsOverlayOpen) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.nKey.wasPressedThisFrame)
        {
            IsNightVisionOn = !IsNightVisionOn;
            ApplyNightAtmosphere(IsNightVisionOn);
            AudioClip click = TacticalAudioBank.GetFlashlightClickClip();
            if (click != null && playerTransform != null)
            {
                AudioSource.PlayClipAtPoint(click, playerTransform.position, 0.65f);
            }
        }

        // Agar o'q-ovoz yoki sirena chalinsa signalizatsiya yoqiladi:
        if (!AlarmTriggered && matchManager.Bots.Count > 0)
        {
            for (int i = 0; i < matchManager.Bots.Count; i++)
            {
                ArenaBotAgent b = matchManager.Bots[i];
                if (b != null && !b.IsDead && b.CurrentAmmo < 29)
                {
                    TriggerStealthAlarm();
                    break;
                }
            }
        }

        if (AlarmTriggered)
        {
            alarmFlashPhase += dt * 7f;
            bool on = Mathf.Sin(alarmFlashPhase) > 0f;
            for (int i = 0; i < warningLights.Length; i++)
            {
                if (warningLights[i] != null) warningLights[i].enabled = on;
            }
        }

        UpdateStageInteractions(kb, dt);
    }

    private void TriggerStealthAlarm()
    {
        if (AlarmTriggered) return;
        AlarmTriggered = true;
        DynamicCombatMusic.TriggerCombatHeat(1.0f);

        GameObject droneObj = new GameObject("Stealth_AlarmDrone");
        FlyingCombatDrone drone = droneObj.AddComponent<FlyingCombatDrone>();
        drone.Initialize(new Vector3(0f, 5.5f, 22f), playerTransform, 110f);
        activeDrones.Add(drone);

        SpawnGuard("TUN_Yordam_1", new Vector3(-20f, 0.08f, 34f), 180f, ArenaBotAgent.BotCombatClass.Assault, 22f);
        SpawnGuard("TUN_Yordam_2", new Vector3(20f, 0.08f, 34f), 180f, ArenaBotAgent.BotCombatClass.Assault, 22f);
    }

    private void UpdateStageInteractions(Keyboard kb, float dt)
    {
        nearbyPrompt = string.Empty;
        actionPending = 0;
        if (playerTransform == null) return;
        Vector3 pPos = playerTransform.position;

        if (Stage == StealthStage.DisableCommNodes)
        {
            if (!termWestDone && termWestPos != null && (pPos - termWestPos.position).sqrMagnitude <= 3.1f * 3.1f)
            {
                nearbyPrompt = "[E]  1-ALOQA TERMINALINI O'CHIRISH";
                actionPending = 1;
            }
            else if (!termEastDone && termEastPos != null && (pPos - termEastPos.position).sqrMagnitude <= 3.1f * 3.1f)
            {
                nearbyPrompt = "[E]  2-ALOQA TERMINALINI O'CHIRISH";
                actionPending = 2;
            }

            if (actionPending != 0 && kb != null && kb.eKey.wasPressedThisFrame)
            {
                if (actionPending == 1)
                {
                    termWestDone = true;
                    TerminalsDisabled++;
                    if (termWestLed != null) termWestLed.enabled = false;
                }
                else
                {
                    termEastDone = true;
                    TerminalsDisabled++;
                    if (termEastLed != null) termEastLed.enabled = false;
                }

                AudioClip hack = TacticalAudioBank.GetTerminalHackClip();
                if (hack != null) AudioSource.PlayClipAtPoint(hack, pPos, 0.85f);

                if (termWestDone && termEastDone)
                {
                    Stage = StealthStage.PlantRadarC4;
                }
            }
        }
        else if (Stage == StealthStage.PlantRadarC4)
        {
            if (radarC4Tr != null && (pPos - radarC4Tr.position).sqrMagnitude <= 3.3f * 3.3f)
            {
                nearbyPrompt = "[E]  RADARGA C4 O'RNATISH";
                actionPending = 3;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    if (radarLed != null) radarLed.enabled = false;
                    Stage = StealthStage.EscapeCountdown;
                    EscapeCountdown = 45f;
                    TriggerStealthAlarm();
                    if (extractBeamObj != null) extractBeamObj.SetActive(true);
                    if (extractLight != null) extractLight.enabled = true;
                    AudioClip hack = TacticalAudioBank.GetTerminalHackClip();
                    if (hack != null) AudioSource.PlayClipAtPoint(hack, pPos, 0.95f);
                }
            }
        }
        else if (Stage == StealthStage.EscapeCountdown)
        {
            EscapeCountdown -= dt;
            if (EscapeCountdown <= 0f)
            {
                if (radarC4Tr != null) TacticalVfxBank.SpawnRocketExplosion(radarC4Tr.position, 2.2f);
                EscapeCountdown = 45f;
                matchManager.ApplyLocalDamageFromBot("RADAR_PORTLASHI", 160f, false, radarC4Tr != null ? radarC4Tr.position : Vector3.zero);
                return;
            }

            Vector3 delta = pPos - extractPos;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 3.2f * 3.2f)
            {
                CompleteMission();
            }
        }
    }

    private void CompleteMission()
    {
        IsMissionComplete = true;
        Stage = StealthStage.Complete;
        if (radarC4Tr != null) TacticalVfxBank.SpawnRocketExplosion(radarC4Tr.position, 2.4f);
        AudioClip boom = TacticalAudioBank.GetRocketExplodeClip();
        if (boom != null && playerTransform != null) AudioSource.PlayClipAtPoint(boom, playerTransform.position, 0.85f);
        matchManager.RefreshControlLock();
    }

    void OnGUI()
    {
        if (!IsMissionActive || matchManager == null) return;
        EnsureStyles();

        if (IsNightVisionOn && !IsMissionComplete && !matchManager.IsOverlayOpen)
        {
            GUI.color = new Color(0.10f, 0.55f, 0.18f, 0.24f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), solidTex);
            GUI.color = new Color(0.18f, 0.95f, 0.35f, 0.72f);
            GUI.Label(new Rect(Screen.width * 0.5f - 110f, 12f, 220f, 24f), "NVG FAOL  [N]", pillStyle);
            GUI.color = Color.white;
        }

        if (IsMissionComplete)
        {
            DrawVictoryOverlay();
            return;
        }

        if (matchManager.IsPaused || matchManager.IsLocalDead) return;

        if (Stage == StealthStage.EscapeCountdown)
        {
            GUI.color = new Color(0.24f, 0.04f, 0.04f, 0.88f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 130f, 40f, 260f, 32f), solidTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(Screen.width * 0.5f - 130f, 40f, 260f, 32f), $"PORTLASHGACHA: {EscapeCountdown:F1} s  ->  CHIQISHGA!", pillStyle);
        }

        if (!string.IsNullOrEmpty(nearbyPrompt))
        {
            float w = 290f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height * 0.5f + 46f;
            GUI.color = new Color(0.04f, 0.09f, 0.12f, 0.88f);
            GUI.DrawTexture(new Rect(x, y, w, 28f), solidTex);
            GUI.color = new Color(0.28f, 0.92f, 1.0f, 0.95f);
            GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y + 2f, w, 24f), nearbyPrompt, promptStyle);
        }
    }

    private void DrawVictoryOverlay()
    {
        float w = 440f;
        float h = 210f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;
        GUI.color = new Color(0.05f, 0.08f, 0.11f, 0.94f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.28f, 0.92f, 0.45f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, 3f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x + 20f, y + 22f, w - 40f, 36f), "TUNGI OPERATSIYA BAJARILDI!", bigStyle);
        GUI.Label(new Rect(x + 20f, y + 66f, w - 40f, 44f),
            "Aloqa uzildi, radar portlatildi va xavfsiz hududga chiqildi.", promptStyle);

        if (GUI.Button(new Rect(x + 40f, y + 136f, 165f, 38f), "QAYTA O'YNASH", btnStyle))
        {
            matchManager.StartNightStealth(matchManager.LocalPlayerName);
        }
        if (GUI.Button(new Rect(x + 235f, y + 136f, 165f, 38f), "BOSH MENYU", btnStyle))
        {
            matchManager.ReturnToLobby();
        }
    }

    private void EnsureStyles()
    {
        if (solidTex == null)
        {
            solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            solidTex.SetPixel(0, 0, Color.white);
            solidTex.Apply();
        }
        if (pillStyle != null) return;
        pillStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        pillStyle.normal.textColor = new Color(1.0f, 0.90f, 0.48f);
        promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        promptStyle.normal.textColor = new Color(0.88f, 0.96f, 1.0f);
        bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        bigStyle.normal.textColor = new Color(0.32f, 0.96f, 0.52f);
        btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
    }

    private Material CreateEmissiveMat(Shader sh, Color baseCol, Color emCol)
    {
        Material m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
        if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
        runtimeMats.Add(m);
        return m;
    }
}
