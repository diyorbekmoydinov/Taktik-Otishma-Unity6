using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Call of Duty / Battlefield uslubidagi aylanuvchi taktik radar (Minimap — Zero-GC, 0 qo'shimcha kamera):
/// - Yuqori-chap burchakda ixcham yarim-shaffof harbiy radar doirasi ([M] bilan yashirish/ko'rsatish mumkin)
/// - Ochiq Shaharda asosiy ko'chalar, Metroda esa tunnel va yon xonalar chizig'ini o'yinchi yo'nalishiga qarab aylantirib ko'rsatadi
/// - Dushman askarlar, zombilar, dronlar, SAM turellar, quvib kelayotgan raketalar, texnikalar va asosiy maqsadni real vaqtda ko'rsatadi
/// </summary>
public class TacticalMinimapHud : MonoBehaviour
{
    private const float RadarDiameter = 150f;
    private const float RadarMarginX = 18f;
    private const float RadarMarginY = 18f;

    private Texture2D radarBgTex;
    private Texture2D dotTex;
    private Texture2D diamondTex;
    private Texture2D triangleTex;
    private Texture2D solidTex;
    private GUIStyle compassStyle;
    private bool minimapVisible = true;
    private Camera cachedCam;

    private static readonly float[] CityRoadCoords = { -165f, -80f, 0f, 80f, 165f };

    void Awake()
    {
        BuildTextures();
    }

    void OnDestroy()
    {
        if (radarBgTex != null) Destroy(radarBgTex);
        if (dotTex != null) Destroy(dotTex);
        if (diamondTex != null) Destroy(diamondTex);
        if (triangleTex != null) Destroy(triangleTex);
        if (solidTex != null) Destroy(solidTex);
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.mKey.wasPressedThisFrame)
        {
            ArenaMatchManager mgr = ArenaMatchManager.Instance;
            if (mgr != null && mgr.Mode != MatchMode.Lobby && !mgr.IsPaused && !mgr.IsOverlayOpen)
            {
                minimapVisible = !minimapVisible;
            }
        }
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !minimapVisible || radarBgTex == null) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr == null || mgr.Mode == MatchMode.Lobby || mgr.IsPaused || mgr.IsLocalDead || mgr.IsOverlayOpen) return;

        Transform viewerTr = ResolveViewerTransform(mgr, out float headingDeg, out bool inAirVehicle, out bool inAnyVehicle);
        if (viewerTr == null) return;

        if (compassStyle == null)
        {
            compassStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        float size = Screen.width < 1024 ? 132f : RadarDiameter;
        float radius = size * 0.5f;
        float cx = RadarMarginX + radius;
        float cy = RadarMarginY + radius;
        float innerR = radius - 8f;

        bool isOpenCity = mgr.Mode == MatchMode.OpenCity;
        float worldRange = inAirVehicle
            ? 195f
            : (inAnyVehicle ? 115f : (isOpenCity ? 78f : 48f));
        float worldToPx = innerR / worldRange;

        float rad = headingDeg * Mathf.Deg2Rad;
        float cosH = Mathf.Cos(rad);
        float sinH = Mathf.Sin(rad);
        Vector3 origin = viewerTr.position;

        // 1. Radar foni (yarim-shaffof qoramtir oyna, halqalar va ko'rish konusi):
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(cx - radius, cy - radius, size, size), radarBgTex);

        // 2. Xarita yo'llari / metro tuneli konturi (aylanuvchi):
        if (isOpenCity)
        {
            DrawCityRoadsOnRadar(origin, cosH, sinH, cx, cy, innerR - 2f, worldToPx);
        }
        else if (mgr.Mode == MatchMode.Campaign)
        {
            DrawMetroLayoutOnRadar(origin, cosH, sinH, cx, cy, innerR - 2f, worldToPx);
        }

        // 3. O'q-dori qutilari (piyoda yaqinida yashil nuqtalar):
        if (!inAnyVehicle)
        {
            Color crateCol = new Color(0.28f, 0.92f, 0.50f, 0.72f);
            for (int i = 0; i < AmmoSupplyCrate.AllCrates.Count; i++)
            {
                AmmoSupplyCrate c = AmmoSupplyCrate.AllCrates[i];
                if (c == null || !c.isActiveAndEnabled || c.IsLooted) continue;
                if (ProjectWorldToRadar(c.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
                {
                    DrawBlip(dotTex, cx + rx, cy + ry, 5f, crateCol);
                }
            }
        }

        // 4. Texnikalar (Vertolyot va Mashinalar — havorang romb):
        Color vehCol = new Color(0.24f, 0.90f, 1.0f, 0.92f);
        for (int i = 0; i < FlyableHelicopterController.ActiveHelicopters.Count; i++)
        {
            FlyableHelicopterController h = FlyableHelicopterController.ActiveHelicopters[i];
            if (h == null || h.IsFlying || h.IsDestroyedOrCrashing) continue;
            if (ProjectWorldToRadar(h.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
            {
                DrawBlip(diamondTex, cx + rx, cy + ry, 9f, vehCol);
            }
        }
        for (int i = 0; i < EscapeCarController.ActiveCars.Count; i++)
        {
            EscapeCarController car = EscapeCarController.ActiveCars[i];
            if (car == null || car.IsDriving || !car.IsUnlocked) continue;
            if (ProjectWorldToRadar(car.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
            {
                DrawBlip(diamondTex, cx + rx, cy + ry, 7f, vehCol);
            }
        }

        // 5. Dushman askarlar:
        Color botCol = new Color(1.0f, 0.24f, 0.20f, 0.94f);
        Color bossCol = new Color(1.0f, 0.56f, 0.10f, 0.98f);
        for (int i = 0; i < mgr.Bots.Count; i++)
        {
            ArenaBotAgent bot = mgr.Bots[i];
            if (bot == null || bot.IsDead || !bot.IsZoneActive) continue;
            if (ProjectWorldToRadar(bot.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
            {
                DrawBlip(dotTex, cx + rx, cy + ry, bot.IsBoss ? 9f : 6f, bot.IsBoss ? bossCol : botCol);
            }
        }

        // 5.5. Ittifoqchi (Do'st) askarlar otryadi — yorqin ko'k-havorang nuqtalar:
        Color allyCol = new Color(0.18f, 0.92f, 1.0f, 0.98f);
        for (int i = 0; i < AlliedSquadMember.ActiveAllies.Count; i++)
        {
            AlliedSquadMember a = AlliedSquadMember.ActiveAllies[i];
            if (a == null || !a.IsAlive) continue;
            if (ProjectWorldToRadar(a.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
            {
                DrawBlip(dotTex, cx + rx, cy + ry, 7.5f, allyCol);
            }
        }

        // 6. Uyg'ongan zombi va haqiqiy suyak-animatsiyali maxsus bio-mutantlar:
        Color zombieCol = new Color(0.98f, 0.16f, 0.42f, 0.92f);
        Color acidMutantCol = new Color(0.28f, 0.98f, 0.34f, 0.96f);
        Color titanCol = new Color(0.92f, 0.22f, 1.0f, 0.98f);
        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead || !m.IsAwake) continue;
            if (ProjectWorldToRadar(m.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
            {
                bool isTitan = m.Variant == LabMonsterAgent.MutantVariant.TitanJuggernaut || m.MaxHealth >= 350f;
                Color c = isTitan ? titanCol : (m.Variant == LabMonsterAgent.MutantVariant.AcidSpitter ? acidMutantCol : zombieCol);
                DrawBlip(dotTex, cx + rx, cy + ry, isTitan ? 10f : (m.IsSpecialVariant ? 7.5f : 6f), c);
            }
        }

        // 7. Dronlar va Turel / SAM batareyalar:
        Color droneCol = new Color(1.0f, 0.62f, 0.18f, 0.92f);
        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone d = FlyingCombatDrone.ActiveDrones[i];
            if (d == null || d.IsDestroyed) continue;
            if (ProjectWorldToRadar(d.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
            {
                DrawBlip(diamondTex, cx + rx, cy + ry, 7f, droneCol);
            }
        }

        float samPulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 10f);
        for (int i = 0; i < AutomatedSentryTurret.ActiveTurrets.Count; i++)
        {
            AutomatedSentryTurret t = AutomatedSentryTurret.ActiveTurrets[i];
            if (t == null || t.IsDestroyed) continue;
            if (ProjectWorldToRadar(t.transform.position, origin, cosH, sinH, worldToPx, innerR, false, out float rx, out float ry))
            {
                Color tc = t.IsAllied
                    ? new Color(0.24f, 0.92f, 1.0f, 0.92f)
                    : (t.HasAntiAirMissiles ? new Color(1.0f, 0.36f, 0.08f, samPulse) : new Color(1.0f, 0.62f, 0.16f, 0.92f));
                DrawBlip(triangleTex, cx + rx, cy + ry, t.HasAntiAirMissiles ? 10f : 8f, tc);
            }
        }

        // 7.5. Ittifoqchi harbiy otryad askarlari (yorqin moviy nuqtalar; yaralangan bo'lsa to'q sariq miltillaydi!):
        if (AlliedSquadMember.ActiveAllies.Count > 0)
        {
            Color squadAllyCol = new Color(0.18f, 0.92f, 1.0f, 0.96f);
            float downedPulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 12f);
            Color downedCol = new Color(1.0f, 0.48f, 0.08f, downedPulse);
            for (int i = 0; i < AlliedSquadMember.ActiveAllies.Count; i++)
            {
                AlliedSquadMember ally = AlliedSquadMember.ActiveAllies[i];
                if (ally == null || !ally.IsAlive || ally.IsMountedInHelicopter) continue;
                if (ProjectWorldToRadar(ally.transform.position, origin, cosH, sinH, worldToPx, innerR, ally.IsDowned, out float ax, out float ay))
                {
                    DrawBlip(ally.IsDowned ? diamondTex : dotTex, cx + ax, cy + ay, ally.IsDowned ? 9.5f : 7.5f, ally.IsDowned ? downedCol : squadAllyCol);
                }
            }
        }

        // 8. Quvib kelayotgan SAM raketalari, Dushman Jangovar Vertolyoti (Boss) va C4 nishonlari:
        for (int i = 0; i < EnemyAttackHelicopter.ActiveHostileHelis.Count; i++)
        {
            EnemyAttackHelicopter eh = EnemyAttackHelicopter.ActiveHostileHelis[i];
            if (eh == null || eh.IsDestroyed) continue;
            if (ProjectWorldToRadar(eh.transform.position, origin, cosH, sinH, worldToPx, innerR, true, out float rx, out float ry))
            {
                DrawBlip(triangleTex, cx + rx, cy + ry, 12f, new Color(1.0f, 0.14f, 0.10f, samPulse));
            }
        }
        for (int i = 0; i < C4ExplosiveObjective.ActiveC4Targets.Count; i++)
        {
            C4ExplosiveObjective c4 = C4ExplosiveObjective.ActiveC4Targets[i];
            if (c4 == null || c4.IsDetonated) continue;
            if (ProjectWorldToRadar(c4.transform.position, origin, cosH, sinH, worldToPx, innerR, true, out float rx, out float ry))
            {
                DrawBlip(diamondTex, cx + rx, cy + ry, 10f, new Color(1.0f, 0.62f, 0.10f, samPulse));
            }
        }
        if (HomingSamMissile.ActiveMissiles.Count > 0 || HostileAirRocket.ActiveRockets.Count > 0)
        {
            float mPulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 24f);
            Color missileCol = new Color(1.0f, 0.12f, 0.08f, mPulse);
            for (int i = 0; i < HomingSamMissile.ActiveMissiles.Count; i++)
            {
                HomingSamMissile m = HomingSamMissile.ActiveMissiles[i];
                if (m == null || !m.IsActive) continue;
                if (ProjectWorldToRadar(m.transform.position, origin, cosH, sinH, worldToPx, innerR, true, out float rx, out float ry))
                {
                    DrawBlip(diamondTex, cx + rx, cy + ry, 10f, missileCol);
                }
            }
            for (int i = 0; i < HostileAirRocket.ActiveRockets.Count; i++)
            {
                HostileAirRocket r = HostileAirRocket.ActiveRockets[i];
                if (r == null || !r.IsActive) continue;
                if (ProjectWorldToRadar(r.transform.position, origin, cosH, sinH, worldToPx, innerR, true, out float rx, out float ry))
                {
                    DrawBlip(diamondTex, cx + rx, cy + ry, 9f, missileCol);
                }
            }
        }

        // 8.5. Ochiq Shahardagi METRO BEKATI kirishi (doimiy ko'rinuvchi moviy "M" belgisi):
        if (mgr.Mode == MatchMode.OpenCity)
        {
            if (ProjectWorldToRadar(OpenCityMissionController.MetroStationEntrancePos, origin, cosH, sinH, worldToPx, innerR, true, out float mx, out float my))
            {
                DrawBlip(dotTex, cx + mx, cy + my, 13f, new Color(0.10f, 0.78f, 1.0f, 0.96f));
                compassStyle.normal.textColor = new Color(0.02f, 0.08f, 0.14f, 1f);
                GUI.color = Color.white;
                GUI.Label(new Rect(cx + mx - 7f, cy + my - 7f, 14f, 14f), "M", compassStyle);
            }
        }

        // 9. Asosiy missiya maqsadi (sariq-oltin romb — uzoqda bo'lsa radar chetida yo'nalish ko'rsatadi):
        if (TryResolveObjectivePos(mgr, out Vector3 objPos))
        {
            if (ProjectWorldToRadar(objPos, origin, cosH, sinH, worldToPx, innerR, true, out float ox, out float oy))
            {
                DrawBlip(diamondTex, cx + ox, cy + oy, 11f, new Color(1.0f, 0.84f, 0.20f, 0.98f));
            }
        }

        // 10. Shimol (N) kompas belgisi radar chetida aylanib turadi:
        float nx = -sinH * (radius - 7f);
        float ny = -cosH * (radius - 7f);
        compassStyle.normal.textColor = new Color(0.86f, 0.94f, 1.0f, 0.92f);
        GUI.color = Color.white;
        GUI.Label(new Rect(cx + nx - 8f, cy + ny - 7f, 16f, 14f), "N", compassStyle);

        // 11. O'yinchi markaziy yo'nalish o'qi:
        DrawBlip(triangleTex, cx, cy, 10f, new Color(0.92f, 1.0f, 0.95f, 0.98f));
        GUI.color = Color.white;
    }

    private Transform ResolveViewerTransform(ArenaMatchManager mgr, out float headingDeg, out bool inAirVehicle, out bool inAnyVehicle)
    {
        inAirVehicle = false;
        inAnyVehicle = false;

        if (FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying)
        {
            inAirVehicle = true;
            inAnyVehicle = true;
            Transform ht = FlyableHelicopterController.ActiveFlyingInstance.transform;
            headingDeg = ht.eulerAngles.y;
            return ht;
        }

        if (cachedCam == null || !cachedCam.isActiveAndEnabled) cachedCam = Camera.main;
        if (mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle) inAnyVehicle = true;
        if (mgr.missionController != null && mgr.missionController.IsPlayerDrivingEscapeCar) inAnyVehicle = true;

        Transform tr = mgr.localMovement != null ? mgr.localMovement.transform : (cachedCam != null ? cachedCam.transform : null);
        if (tr == null)
        {
            headingDeg = 0f;
            return null;
        }

        Vector3 fwd = cachedCam != null ? cachedCam.transform.forward : tr.forward;
        fwd.y = 0f;
        headingDeg = fwd.sqrMagnitude > 0.001f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : tr.eulerAngles.y;
        return tr;
    }

    private static bool TryResolveObjectivePos(ArenaMatchManager mgr, out Vector3 objPos)
    {
        objPos = Vector3.zero;
        if (mgr.Mode == MatchMode.Solo && mgr.IsArenaBeaconActive)
        {
            objPos = ArenaMatchManager.ArenaBeaconWorldPos;
            return true;
        }
        if (mgr.Mode == MatchMode.Campaign && mgr.missionController != null)
        {
            return mgr.missionController.TryGetObjectiveWorldPos(out objPos);
        }
        if (mgr.Mode == MatchMode.OpenCity && mgr.openCityController != null)
        {
            return mgr.openCityController.TryGetObjectiveWorldPos(out objPos);
        }
        if (mgr.Mode == MatchMode.NightStealth && mgr.nightStealthController != null)
        {
            return mgr.nightStealthController.TryGetObjectiveWorldPos(out objPos);
        }
        if (mgr.Mode == MatchMode.Survival && mgr.survivalController != null)
        {
            return mgr.survivalController.TryGetObjectiveWorldPos(out objPos);
        }
        return false;
    }

    private static bool ProjectWorldToRadar(
        Vector3 worldPos,
        Vector3 origin,
        float cosH,
        float sinH,
        float worldToPx,
        float maxRadiusPx,
        bool clampToEdge,
        out float rx,
        out float ry)
    {
        float dx = worldPos.x - origin.x;
        float dz = worldPos.z - origin.z;

        // O'yinchi yuziga nisbatan koordinata (+localZ = tepaga, +localX = o'ngga):
        float localX = dx * cosH - dz * sinH;
        float localZ = dx * sinH + dz * cosH;

        rx = localX * worldToPx;
        ry = -localZ * worldToPx;

        float sq = rx * rx + ry * ry;
        float maxSq = maxRadiusPx * maxRadiusPx;
        if (sq > maxSq)
        {
            if (!clampToEdge) return false;
            float inv = maxRadiusPx / Mathf.Sqrt(sq);
            rx *= inv;
            ry *= inv;
        }
        return true;
    }

    private void DrawCityRoadsOnRadar(Vector3 origin, float cosH, float sinH, float cx, float cy, float clipR, float worldToPx)
    {
        Color roadCol = new Color(0.42f, 0.56f, 0.64f, 0.26f);
        for (int i = 0; i < CityRoadCoords.Length; i++)
        {
            float c = CityRoadCoords[i];
            DrawClippedWorldSegment(new Vector3(c, 0f, -220f), new Vector3(c, 0f, 220f), origin, cosH, sinH, cx, cy, clipR, worldToPx, 2.2f, roadCol);
            DrawClippedWorldSegment(new Vector3(-220f, 0f, c), new Vector3(220f, 0f, c), origin, cosH, sinH, cx, cy, clipR, worldToPx, 2.2f, roadCol);
        }
    }

    private void DrawMetroLayoutOnRadar(Vector3 origin, float cosH, float sinH, float cx, float cy, float clipR, float worldToPx)
    {
        Color hallCol = new Color(0.38f, 0.62f, 0.72f, 0.30f);
        // Asosiy metro yo'lagi (z = 0..560):
        DrawClippedWorldSegment(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 560f), origin, cosH, sinH, cx, cy, clipR, worldToPx, 3.0f, hallCol);
        // Yon xonalar (1-zona Ombor, 2-zona Generator va Terminal, 4-zona Karantin):
        DrawClippedWorldSegment(new Vector3(0f, 0f, 42f), new Vector3(22f, 0f, 42f), origin, cosH, sinH, cx, cy, clipR, worldToPx, 2.2f, hallCol);
        DrawClippedWorldSegment(new Vector3(-34f, 0f, 86f), new Vector3(15f, 0f, 86f), origin, cosH, sinH, cx, cy, clipR, worldToPx, 2.2f, hallCol);
        DrawClippedWorldSegment(new Vector3(-36f, 0f, 212f), new Vector3(0f, 0f, 212f), origin, cosH, sinH, cx, cy, clipR, worldToPx, 2.2f, hallCol);
    }

    private void DrawClippedWorldSegment(
        Vector3 worldA,
        Vector3 worldB,
        Vector3 origin,
        float cosH,
        float sinH,
        float cx,
        float cy,
        float clipR,
        float worldToPx,
        float thickness,
        Color col)
    {
        float ax = (worldA.x - origin.x) * cosH - (worldA.z - origin.z) * sinH;
        float ay = -((worldA.x - origin.x) * sinH + (worldA.z - origin.z) * cosH);
        float bx = (worldB.x - origin.x) * cosH - (worldB.z - origin.z) * sinH;
        float by = -((worldB.x - origin.x) * sinH + (worldB.z - origin.z) * cosH);

        ax *= worldToPx; ay *= worldToPx;
        bx *= worldToPx; by *= worldToPx;

        // Doira (0,0,clipR) bilan kesishish nuqtalarini topamiz:
        float dx = bx - ax;
        float dy = by - ay;
        float a = dx * dx + dy * dy;
        if (a < 0.001f) return;
        float b = 2f * (ax * dx + ay * dy);
        float c = ax * ax + ay * ay - clipR * clipR;
        float disc = b * b - 4f * a * c;
        if (disc <= 0f) return;

        float sqrtD = Mathf.Sqrt(disc);
        float t0 = Mathf.Clamp01((-b - sqrtD) / (2f * a));
        float t1 = Mathf.Clamp01((-b + sqrtD) / (2f * a));
        if (t1 - t0 <= 0.001f) return;

        float p0x = cx + ax + dx * t0;
        float p0y = cy + ay + dy * t0;
        float p1x = cx + ax + dx * t1;
        float p1y = cy + ay + dy * t1;

        float segDx = p1x - p0x;
        float segDy = p1y - p0y;
        float len = Mathf.Sqrt(segDx * segDx + segDy * segDy);
        if (len < 1.5f) return;

        float angle = Mathf.Atan2(segDy, segDx) * Mathf.Rad2Deg;
        Matrix4x4 prev = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, new Vector2(p0x, p0y));
        GUI.color = col;
        GUI.DrawTexture(new Rect(p0x, p0y - thickness * 0.5f, len, thickness), solidTex);
        GUI.matrix = prev;
    }

    private static void DrawBlip(Texture2D tex, float x, float y, float size, Color col)
    {
        GUI.color = col;
        GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), tex);
    }

    private void BuildTextures()
    {
        solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        solidTex.SetPixel(0, 0, Color.white);
        solidTex.Apply();

        // 1. Silliq harbiy radar doirasi (192x192):
        const int sz = 192;
        radarBgTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] px = new Color32[sz * sz];
        float half = (sz - 1) * 0.5f;
        float outerR = half - 1.5f;

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = x - half;
                float dy = y - half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > outerR + 1f)
                {
                    px[y * sz + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float edgeA = Mathf.Clamp01(outerR + 0.5f - r);
                // Asosiy qoramtir-ko'kish taktik oyna foni:
                Color col = new Color(0.035f, 0.055f, 0.075f, 0.72f * edgeA);

                // Yuqoriga qaragan engil ko'rish konusi (FOV cone):
                if (dy > 0f && r > 6f && r < outerR - 4f)
                {
                    float ang = Mathf.Abs(Mathf.Atan2(dx, dy)) * Mathf.Rad2Deg;
                    if (ang < 34f)
                    {
                        float coneFade = (1f - ang / 34f) * (1f - r / outerR) * 0.22f;
                        col.r += 0.16f * coneFade;
                        col.g += 0.72f * coneFade;
                        col.b += 0.64f * coneFade;
                        col.a = Mathf.Min(0.92f, col.a + coneFade * 0.65f);
                    }
                }

                // Ichki masofa halqalari (35% va 68%):
                float r1 = Mathf.Abs(r - outerR * 0.35f);
                float r2 = Mathf.Abs(r - outerR * 0.68f);
                if (r1 < 0.85f || r2 < 0.85f)
                {
                    col = Color.Lerp(col, new Color(0.36f, 0.68f, 0.76f, 0.30f), 0.55f);
                }

                // Ingichka markaziy o'qlar:
                if (r < outerR - 4f && (Mathf.Abs(dx) < 0.65f || Mathf.Abs(dy) < 0.65f))
                {
                    col = Color.Lerp(col, new Color(0.34f, 0.60f, 0.68f, 0.22f), 0.45f);
                }

                // Tashqi yorqin chegaraviy halqa:
                if (r >= outerR - 2.4f && r <= outerR + 0.4f)
                {
                    col = new Color(0.36f, 0.76f, 0.86f, 0.78f * edgeA);
                }

                px[y * sz + x] = col;
            }
        }
        radarBgTex.SetPixels32(px);
        radarBgTex.Apply(false, true);

        // 2. Nuqta (Circle) blipi:
        dotTex = BuildShapeTexture(24, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return Mathf.Clamp01((0.86f - d) * 4.5f);
        });

        // 3. Romb (Diamond) blipi:
        diamondTex = BuildShapeTexture(24, (u, v) =>
        {
            float d = Mathf.Abs(u) + Mathf.Abs(v);
            return Mathf.Clamp01((0.92f - d) * 4.5f);
        });

        // 4. Uchburchak (Up-pointing Arrow/Triangle) blipi:
        triangleTex = BuildShapeTexture(24, (u, v) =>
        {
            // v = +1 tepada, v = -1 pastda:
            if (v < -0.68f || v > 0.90f) return 0f;
            float halfW = (0.90f - v) * 0.52f;
            float edge = halfW - Mathf.Abs(u);
            if (edge <= 0f) return 0f;
            // Pastki qismida yengil V-o'yiq:
            if (v < -0.32f && Mathf.Abs(u) < (-0.32f - v) * 0.85f) return 0f;
            return Mathf.Clamp01(edge * 5.0f);
        });
    }

    private static Texture2D BuildShapeTexture(int sz, System.Func<float, float, float> alphaEval)
    {
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] data = new Color32[sz * sz];
        float inv = 2f / (sz - 1);
        for (int y = 0; y < sz; y++)
        {
            float v = y * inv - 1f;
            for (int x = 0; x < sz; x++)
            {
                float u = x * inv - 1f;
                float a = Mathf.Clamp01(alphaEval(u, v));
                data[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels32(data);
        tex.Apply(false, true);
        return tex;
    }
}
