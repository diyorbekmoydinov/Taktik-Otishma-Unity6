using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// TIRIK QOLISH (Survival Waves) REJIMI:
/// - To'lqinma-to'lqin kuchayadigan askarlar (Shturm, Snayper, Og'ir), Zombilar va Dronlar
/// - Markaziy Terminal orqali ochkoga o'q-dori, dori/qalqon, kuchli qurollar va ITTIFOQCHI TUREL qo'yish
/// </summary>
public class SurvivalWaveController : MonoBehaviour
{
    public bool IsMissionActive { get; private set; }
    public bool IsGameOver { get; private set; }
    public int CurrentWave { get; private set; }
    public int Points { get; private set; }
    public int TotalKills { get; private set; }
    public int EnemiesRemaining { get; private set; }

    private ArenaMatchManager matchManager;
    private Transform playerTransform;

    private GameObject survivalRoot;
    private Transform supplyTerminalTr;
    private readonly List<ArenaBotAgent> waveBots = new List<ArenaBotAgent>(16);
    private readonly List<LabMonsterAgent> waveZombies = new List<LabMonsterAgent>(16);
    private readonly List<FlyingCombatDrone> waveDrones = new List<FlyingCombatDrone>(8);
    private readonly List<AutomatedSentryTurret> alliedTurrets = new List<AutomatedSentryTurret>(4);
    private readonly List<Material> runtimeMats = new List<Material>(4);

    private readonly List<ArenaBotAgent> rewardedBots = new List<ArenaBotAgent>(16);
    private readonly List<LabMonsterAgent> rewardedZombies = new List<LabMonsterAgent>(16);
    private readonly List<FlyingCombatDrone> rewardedDrones = new List<FlyingCombatDrone>(8);

    private float betweenWaveTimer;
    private bool inWaveBreak;
    private bool isNearTerminal;
    private int weaponUpgradeTier;
    private readonly Vector3 terminalPos = new Vector3(0f, 0.02f, -24f);

    private Texture2D solidTex;
    private GUIStyle headerStyle;
    private GUIStyle shopStyle;
    private GUIStyle bigStyle;
    private GUIStyle btnStyle;

    private static readonly Vector3[] ArenaWaveSpawns =
    {
        new Vector3(-28f, 0.08f, 2f),
        new Vector3( 28f, 0.08f, 2f),
        new Vector3(  0f, 0.08f, 39f),
        new Vector3(-18f, 0.08f, 24f),
        new Vector3( 18f, 0.08f, 24f),
        new Vector3(-34f, 0.08f, -18f),
        new Vector3( 34f, 0.08f, -18f),
        new Vector3(  0f, 0.08f, 14f)
    };

    public void StartSurvival(ArenaMatchManager mgr, Transform playerTr)
    {
        TeardownMission();
        matchManager = mgr;
        playerTransform = playerTr;

        IsMissionActive = true;
        IsGameOver = false;
        CurrentWave = 0;
        Points = 250;
        TotalKills = 0;
        EnemiesRemaining = 0;
        weaponUpgradeTier = 0;
        betweenWaveTimer = 2.0f;
        inWaveBreak = true;

        BuildSupplyTerminal();

        if (matchManager != null && matchManager.localMovement != null)
        {
            matchManager.localMovement.TeleportTo(new Vector3(0f, 0.08f, -34f), 0f);
        }
        if (matchManager != null && matchManager.fpsWeapon != null)
        {
            matchManager.fpsWeapon.ReinitializeLoadout();
        }
    }

    public void TeardownMission()
    {
        IsMissionActive = false;
        IsGameOver = false;

        ClearWaveActors();

        for (int i = 0; i < alliedTurrets.Count; i++)
        {
            if (alliedTurrets[i] != null) Destroy(alliedTurrets[i].gameObject);
        }
        alliedTurrets.Clear();

        if (survivalRoot != null)
        {
            Destroy(survivalRoot);
            survivalRoot = null;
        }
        for (int i = 0; i < runtimeMats.Count; i++)
        {
            if (runtimeMats[i] != null) Destroy(runtimeMats[i]);
        }
        runtimeMats.Clear();
    }

    private void ClearWaveActors()
    {
        for (int i = 0; i < waveBots.Count; i++) if (waveBots[i] != null) Destroy(waveBots[i].gameObject);
        for (int i = 0; i < waveZombies.Count; i++) if (waveZombies[i] != null) Destroy(waveZombies[i].gameObject);
        for (int i = 0; i < waveDrones.Count; i++) if (waveDrones[i] != null) Destroy(waveDrones[i].gameObject);
        waveBots.Clear();
        waveZombies.Clear();
        waveDrones.Clear();
        rewardedBots.Clear();
        rewardedZombies.Clear();
        rewardedDrones.Clear();
    }

    public bool TryGetObjectiveWorldPos(out Vector3 pos)
    {
        if (!IsMissionActive || IsGameOver)
        {
            pos = Vector3.zero;
            return false;
        }
        pos = terminalPos + Vector3.up * 1.4f;
        return true;
    }

    public void TriggerGameOver()
    {
        if (!IsMissionActive || IsGameOver) return;
        IsGameOver = true;
        GameSettingsAndSave.RecordSurvivalResult(CurrentWave, Points);
        matchManager?.RefreshControlLock();
    }

    void OnDestroy()
    {
        if (solidTex != null) Destroy(solidTex);
    }

    private void BuildSupplyTerminal()
    {
        survivalRoot = new GameObject("Survival_Root");
        GameObject term = new GameObject("Survival_SupplyTerminal");
        term.transform.SetParent(survivalRoot.transform, false);
        term.transform.position = terminalPos;
        supplyTerminalTr = term.transform;

        GameObject prop = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-supply-box", "CityProps/PH/ammo_box/ammo_box_1k");
        if (prop != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(term.transform, "ShopCrate", prop, 1.45f, Vector3.zero, 0f, worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        else
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(term.transform, false);
            box.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            box.transform.localScale = new Vector3(1.2f, 1.1f, 0.9f);
        }

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material cyanMat = new Material(sh);
        if (cyanMat.HasProperty("_BaseColor")) cyanMat.SetColor("_BaseColor", new Color(0.20f, 0.88f, 1.0f));
        cyanMat.EnableKeyword("_EMISSION");
        if (cyanMat.HasProperty("_EmissionColor")) cyanMat.SetColor("_EmissionColor", new Color(0.25f, 1.4f, 1.8f));
        runtimeMats.Add(cyanMat);

        GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beacon.layer = 2;
        beacon.transform.SetParent(term.transform, false);
        beacon.transform.localPosition = new Vector3(0f, 2.1f, 0f);
        beacon.transform.localScale = new Vector3(0.18f, 1.8f, 0.18f);
        Destroy(beacon.GetComponent<Collider>());
        Renderer br = beacon.GetComponent<Renderer>();
        if (br != null)
        {
            br.sharedMaterial = cyanMat;
            br.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    void Update()
    {
        if (!IsMissionActive || IsGameOver || matchManager == null || matchManager.IsOverlayOpen) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        TrackKillsAndRemaining();
        UpdateShopInteraction();

        if (inWaveBreak)
        {
            betweenWaveTimer -= dt;
            if (betweenWaveTimer <= 0f)
            {
                StartNextWave();
            }
        }
        else if (EnemiesRemaining == 0)
        {
            inWaveBreak = true;
            betweenWaveTimer = 7.5f;
            Points += 150 + CurrentWave * 40;
            GameSettingsAndSave.RecordSurvivalResult(CurrentWave, Points);
        }
    }

    private void TrackKillsAndRemaining()
    {
        int alive = 0;

        for (int i = 0; i < waveBots.Count; i++)
        {
            ArenaBotAgent b = waveBots[i];
            if (b == null) continue;
            if (!b.IsDead)
            {
                alive++;
            }
            else if (!rewardedBots.Contains(b))
            {
                rewardedBots.Add(b);
                TotalKills++;
                Points += (b.IsBoss || b.CombatClass == ArenaBotAgent.BotCombatClass.Heavy) ? 250 : 120;
            }
        }

        for (int i = 0; i < waveZombies.Count; i++)
        {
            LabMonsterAgent m = waveZombies[i];
            if (m == null) continue;
            if (!m.IsDead)
            {
                alive++;
            }
            else if (!rewardedZombies.Contains(m))
            {
                rewardedZombies.Add(m);
                TotalKills++;
                Points += 100;
                GameSettingsAndSave.RecordKill();
            }
        }

        for (int i = 0; i < waveDrones.Count; i++)
        {
            FlyingCombatDrone d = waveDrones[i];
            if (d == null) continue;
            if (!d.IsDestroyed)
            {
                alive++;
            }
            else if (!rewardedDrones.Contains(d))
            {
                rewardedDrones.Add(d);
                TotalKills++;
                Points += 250;
            }
        }

        EnemiesRemaining = alive;
    }

    private void StartNextWave()
    {
        inWaveBreak = false;
        ClearWaveActors();
        matchManager.Bots.Clear();
        CurrentWave++;

        int botCount = Mathf.Min(7, 2 + CurrentWave);
        int zombieCount = Mathf.Min(6, 2 + CurrentWave);
        int droneCount = CurrentWave >= 3 ? Mathf.Min(3, 1 + (CurrentWave - 3) / 2) : 0;

        for (int i = 0; i < botCount; i++)
        {
            Vector3 sp = ArenaWaveSpawns[(i + CurrentWave) % ArenaWaveSpawns.Length];
            GameObject go = new GameObject($"SURV_Bot_{CurrentWave}_{i}");
            ArenaBotAgent bot = go.AddComponent<ArenaBotAgent>();
            bot.Initialize(go.name, sp, 180f, playerTransform);
            bot.NoRespawn = true;

            if (CurrentWave >= 2 && i == 0)
            {
                bot.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Heavy);
            }
            else if (CurrentWave >= 2 && i == 1)
            {
                bot.ConfigureCombatClass(ArenaBotAgent.BotCombatClass.Sniper);
            }
            if ((CurrentWave % 3) == 0 && i == 0)
            {
                bot.ConfigureCampaignBot(sp, 18f, 45f, 320f, 100f, true);
            }
            waveBots.Add(bot);
            matchManager.Bots.Add(bot);
        }

        for (int i = 0; i < zombieCount; i++)
        {
            Vector3 sp = ArenaWaveSpawns[(i * 2 + 1) % ArenaWaveSpawns.Length] + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
            string prefabPath = (i % 2 == 0) ? "Monsters/Zombie/Prefabs/Zombie3" : "Monsters/Zombie/Prefabs/Zombie2";
            GameObject zGo = new GameObject($"SURV_Zombie_{CurrentWave}_{i}");
            LabMonsterAgent monster = zGo.AddComponent<LabMonsterAgent>();
            monster.Initialize(
                zGo.name,
                prefabPath,
                sp,
                180f,
                Vector3.back * 2f,
                110f + CurrentWave * 18f,
                5.8f + Mathf.Min(1.6f, CurrentWave * 0.25f),
                16f + CurrentWave * 1.5f,
                playerTransform,
                null,
                "Z_Walk_InPlace",
                1.35f,
                2.55f);
            monster.StartRoamActive();
            waveZombies.Add(monster);
        }

        for (int i = 0; i < droneCount; i++)
        {
            Vector3 sp = new Vector3(-12f + i * 12f, 5.2f, 18f);
            GameObject dGo = new GameObject($"SURV_Drone_{CurrentWave}_{i}");
            FlyingCombatDrone drone = dGo.AddComponent<FlyingCombatDrone>();
            drone.Initialize(sp, playerTransform, 110f + CurrentWave * 12f);
            waveDrones.Add(drone);
        }

        DynamicCombatMusic.TriggerCombatHeat(0.9f);
    }

    private void UpdateShopInteraction()
    {
        isNearTerminal = false;
        if (playerTransform == null || supplyTerminalTr == null) return;
        Vector3 d = playerTransform.position - supplyTerminalTr.position;
        d.y = 0f;
        isNearTerminal = d.sqrMagnitude <= 3.6f * 3.6f;
        if (!isNearTerminal) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame && Points >= 200)
        {
            Points -= 200;
            matchManager.fpsWeapon?.RefillAllAmmo();
            PlayShopSound();
        }
        else if (kb.digit2Key.wasPressedThisFrame && Points >= 250)
        {
            Points -= 250;
            matchManager.HealLocalPlayer(100f, 50f);
            matchManager.AddStimpack(1);
            PlayShopSound();
        }
        else if (kb.digit3Key.wasPressedThisFrame && Points >= 500 && alliedTurrets.Count < 3)
        {
            Points -= 500;
            DeployAlliedTurret();
            PlayShopSound();
        }
        else if (kb.digit4Key.wasPressedThisFrame && Points >= 400 && weaponUpgradeTier < 3)
        {
            Points -= 400;
            weaponUpgradeTier++;
            WeaponId nextWep = weaponUpgradeTier == 1 ? WeaponId.Saiga : (weaponUpgradeTier == 2 ? WeaponId.AK74M : WeaponId.SniperRifle);
            matchManager.fpsWeapon?.GiveWeaponToPlayer(nextWep);
            PlayShopSound();
        }
    }

    private void DeployAlliedTurret()
    {
        GameObject turretPrefab = AutomatedSentryTurret.LoadPreferredTurretPrefab();
        Vector3 spawnPos = playerTransform.position + playerTransform.forward * 2.2f;
        spawnPos.y = 0f;
        float yaw = playerTransform.eulerAngles.y;

        GameObject go;
        if (turretPrefab != null)
        {
            go = RealisticPropHelper.SpawnFittedByMaxDim(survivalRoot.transform, "AlliedTurret_" + alliedTurrets.Count, turretPrefab, 2.0f, spawnPos, yaw, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(survivalRoot.transform, false);
            go.transform.position = spawnPos + Vector3.up * 0.6f;
        }

        if (go != null)
        {
            AutomatedSentryTurret t = go.AddComponent<AutomatedSentryTurret>();
            t.InitializeAllied("ITTIFOQCHI_TUREL", yaw, 360f);
            alliedTurrets.Add(t);
        }
    }

    private void PlayShopSound()
    {
        AudioClip clip = TacticalAudioBank.GetSupplyPickupClip();
        if (clip != null && playerTransform != null)
        {
            AudioSource.PlayClipAtPoint(clip, playerTransform.position, 0.85f);
        }
    }

    void OnGUI()
    {
        if (!IsMissionActive || matchManager == null) return;
        EnsureStyles();

        if (IsGameOver)
        {
            DrawGameOver();
            return;
        }

        if (matchManager.IsPaused || matchManager.IsLocalDead) return;

        // Yuqori markazdagi ixcham To'lqin qatori:
        float bw = 340f;
        float bx = (Screen.width - bw) * 0.5f;
        GUI.color = new Color(0.05f, 0.08f, 0.12f, 0.85f);
        GUI.DrawTexture(new Rect(bx, 12f, bw, 28f), solidTex);
        GUI.color = Color.white;
        string status = inWaveBreak
            ? $"TO'LQIN {CurrentWave + 1} BOSHLANMOQDA ({betweenWaveTimer:F0}s)   |   ${Points}"
            : $"TO'LQIN {CurrentWave}   |   DUSHMAN: {EnemiesRemaining}   |   ${Points}";
        GUI.Label(new Rect(bx, 12f, bw, 28f), status, headerStyle);

        if (isNearTerminal)
        {
            float sw = 320f;
            float sh = 128f;
            float sx = (Screen.width - sw) * 0.5f;
            float sy = Screen.height * 0.5f + 46f;
            GUI.color = new Color(0.04f, 0.07f, 0.10f, 0.90f);
            GUI.DrawTexture(new Rect(sx, sy, sw, sh), solidTex);
            GUI.color = new Color(0.24f, 0.88f, 1.0f, 0.95f);
            GUI.DrawTexture(new Rect(sx, sy, sw, 2.5f), solidTex);
            GUI.color = Color.white;

            GUI.Label(new Rect(sx + 10f, sy + 6f, sw - 20f, 22f), $"TA'MINOT TERMINALI (Balans: ${Points})", headerStyle);
            GUI.Label(new Rect(sx + 12f, sy + 28f, sw - 24f, 22f), "[1] O'q-dori to'ldirish ($200)", shopStyle);
            GUI.Label(new Rect(sx + 12f, sy + 50f, sw - 24f, 22f), "[2] Jon + Qalqon + Dori ($250)", shopStyle);
            GUI.Label(new Rect(sx + 12f, sy + 72f, sw - 24f, 22f), $"[3] Avto-Turel qo'yish ($500) [{alliedTurrets.Count}/3]", shopStyle);
            string wepName = weaponUpgradeTier == 0 ? "Saiga-12" : (weaponUpgradeTier == 1 ? "AK-74M" : (weaponUpgradeTier == 2 ? "Snayper" : "MAKSIMAL"));
            GUI.Label(new Rect(sx + 12f, sy + 94f, sw - 24f, 22f), $"[4] Qurol: {wepName} ($400)", shopStyle);
        }
    }

    private void DrawGameOver()
    {
        float w = 420f;
        float h = 210f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;
        GUI.color = new Color(0.06f, 0.06f, 0.09f, 0.94f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.95f, 0.25f, 0.22f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, w, 3f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x + 20f, y + 20f, w - 40f, 36f), $"TIRIK QOLISH TUGADI — {CurrentWave}-TO'LQIN", bigStyle);
        GUI.Label(new Rect(x + 20f, y + 66f, w - 40f, 44f),
            $"Yo'q qilinganlar: {TotalKills}   |   Ball: ${Points}\nRekord: {GameSettingsAndSave.BestSurvivalWave}-to'lqin", shopStyle);

        if (GUI.Button(new Rect(x + 35f, y + 136f, 160f, 38f), "QAYTA BOSHLASH", btnStyle))
        {
            matchManager.StartSurvival(matchManager.LocalPlayerName);
        }
        if (GUI.Button(new Rect(x + 225f, y + 136f, 160f, 38f), "BOSH MENYU", btnStyle))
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
        if (headerStyle != null) return;
        headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        headerStyle.normal.textColor = new Color(0.32f, 0.92f, 1.0f);
        shopStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        shopStyle.normal.textColor = Color.white;
        bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        bigStyle.normal.textColor = new Color(1.0f, 0.35f, 0.30f);
        btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
    }
}
