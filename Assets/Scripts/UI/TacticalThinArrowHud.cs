using UnityEngine;

/// <summary>
/// Odamlar (dushmanlar) va muhim obyektlarga (maqsad, mashina, vertolyot, o'q qutisi)
/// ishora qiluvchi ingichka, ko'zga yoqimli strelkalar tizimi (Zero-GC OnGUI).
/// </summary>
public class TacticalThinArrowHud : MonoBehaviour
{
    private struct TrackedTarget
    {
        public Vector3 WorldPos;
        public float DistSq;
    }

    private const int MaxEnemyArrows = 6;
    private const int MaxCrateArrows = 2;
    private const int MaxVehicleArrows = 3;

    private static string[] distStrings;

    private readonly TrackedTarget[] enemySlots = new TrackedTarget[MaxEnemyArrows];
    private readonly TrackedTarget[] crateSlots = new TrackedTarget[MaxCrateArrows];
    private readonly TrackedTarget[] vehicleSlots = new TrackedTarget[MaxVehicleArrows];

    private Texture2D thinArrowUpTex;
    private Texture2D thinDownChevronTex;
    private GUIStyle distLabelStyle;
    private Camera cachedCam;

    private static readonly Color EnemyArrowCol = new Color(1.0f, 0.25f, 0.22f, 0.90f);
    private static readonly Color ObjectiveArrowCol = new Color(1.0f, 0.83f, 0.28f, 0.95f);
    private static readonly Color VehicleArrowCol = new Color(0.24f, 0.91f, 1.0f, 0.86f);
    private static readonly Color CrateArrowCol = new Color(0.30f, 0.92f, 0.48f, 0.82f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        distStrings = null;
    }

    void Start()
    {
        EnsureDistStrings();
        BuildArrowTextures();
    }

    void OnDestroy()
    {
        if (thinArrowUpTex != null) Destroy(thinArrowUpTex);
        if (thinDownChevronTex != null) Destroy(thinDownChevronTex);
    }

    private static void EnsureDistStrings()
    {
        if (distStrings != null) return;
        distStrings = new string[301];
        for (int i = 0; i < distStrings.Length; i++)
        {
            distStrings[i] = i + "m";
        }
    }

    private static string GetDistLabel(float meters)
    {
        if (distStrings == null) EnsureDistStrings();
        int m = Mathf.Clamp(Mathf.RoundToInt(meters), 0, distStrings.Length - 1);
        return distStrings[m];
    }

    private void BuildArrowTextures()
    {
        if (thinArrowUpTex == null) thinArrowUpTex = CreateThinUpArrowTexture();
        if (thinDownChevronTex == null) thinDownChevronTex = CreateThinDownChevronTexture();
    }

    private static Texture2D CreateThinUpArrowTexture()
    {
        const int sz = 32;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[sz * sz];

        Vector2 tip = new Vector2(15.5f, 27.5f);
        Vector2 leftWing = new Vector2(7.5f, 17.5f);
        Vector2 rightWing = new Vector2(23.5f, 17.5f);
        Vector2 stemBottom = new Vector2(15.5f, 6.0f);

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2(x, y);
                float dLeft = DistToSegment(p, tip, leftWing);
                float dRight = DistToSegment(p, tip, rightWing);
                float dStem = DistToSegment(p, tip, stemBottom);
                float d = Mathf.Min(dLeft, Mathf.Min(dRight, dStem));

                float fillAlpha = Mathf.Clamp01((1.25f - d) * 1.35f);
                float outlineAlpha = Mathf.Clamp01((2.25f - d) * 0.95f) * 0.55f;

                if (fillAlpha > 0.01f)
                {
                    float lum = 1f;
                    float a = Mathf.Max(fillAlpha, outlineAlpha);
                    byte cVal = (byte)Mathf.RoundToInt(Mathf.Lerp(0f, 255f * lum, fillAlpha / a));
                    px[y * sz + x] = new Color32(cVal, cVal, cVal, (byte)Mathf.RoundToInt(a * 255f));
                }
                else if (outlineAlpha > 0.01f)
                {
                    px[y * sz + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(outlineAlpha * 255f));
                }
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateThinDownChevronTexture()
    {
        const int sz = 32;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[sz * sz];

        Vector2 tip = new Vector2(15.5f, 10.5f);
        Vector2 leftWing = new Vector2(7.0f, 20.5f);
        Vector2 rightWing = new Vector2(24.0f, 20.5f);

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2(x, y);
                float d = Mathf.Min(DistToSegment(p, tip, leftWing), DistToSegment(p, tip, rightWing));

                float fillAlpha = Mathf.Clamp01((1.30f - d) * 1.35f);
                float outlineAlpha = Mathf.Clamp01((2.35f - d) * 0.95f) * 0.58f;

                if (fillAlpha > 0.01f)
                {
                    float a = Mathf.Max(fillAlpha, outlineAlpha);
                    byte cVal = (byte)Mathf.RoundToInt(Mathf.Lerp(0f, 255f, fillAlpha / a));
                    px[y * sz + x] = new Color32(cVal, cVal, cVal, (byte)Mathf.RoundToInt(a * 255f));
                }
                else if (outlineAlpha > 0.01f)
                {
                    px[y * sz + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(outlineAlpha * 255f));
                }
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.0001f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        return Vector2.Distance(p, a + ab * t);
    }

    private void EnsureStyle()
    {
        if (distLabelStyle != null) return;
        distLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        distLabelStyle.normal.textColor = Color.white;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr == null || mgr.Mode == MatchMode.Lobby || mgr.IsOverlayOpen) return;
        if (mgr.fpsWeapon != null && mgr.fpsWeapon.IsSniperScoped) return;

        Camera cam = ResolveCamera(mgr);
        if (cam == null) return;

        BuildArrowTextures();
        EnsureStyle();

        Vector3 viewerPos = mgr.localMovement != null ? mgr.localMovement.transform.position : cam.transform.position;

        DrawEnemies(mgr, cam, viewerPos);
        DrawPrimaryObjective(mgr, cam, viewerPos);
        DrawVehiclesAndCrates(mgr, cam, viewerPos);
        GUI.color = Color.white;
    }

    private Camera ResolveCamera(ArenaMatchManager mgr)
    {
        if (mgr.fpsWeapon != null && mgr.fpsWeapon.playerCamera != null)
        {
            cachedCam = mgr.fpsWeapon.playerCamera;
            return cachedCam;
        }
        if (cachedCam == null || !cachedCam.isActiveAndEnabled)
        {
            cachedCam = Camera.main;
        }
        return cachedCam;
    }

    private void DrawEnemies(ArenaMatchManager mgr, Camera cam, Vector3 viewerPos)
    {
        int count = 0;
        const float maxRangeSq = 120f * 120f;

        for (int i = 0; i < mgr.Bots.Count; i++)
        {
            ArenaBotAgent b = mgr.Bots[i];
            if (b == null || b.IsDead || !b.IsZoneActive) continue;
            Vector3 p = b.transform.position + Vector3.up * 2.05f;
            InsertNearest(enemySlots, ref count, MaxEnemyArrows, p, (p - viewerPos).sqrMagnitude, maxRangeSq);
        }

        for (int i = 0; i < LabMonsterAgent.ActiveMonsters.Count; i++)
        {
            LabMonsterAgent m = LabMonsterAgent.ActiveMonsters[i];
            if (m == null || m.IsDead) continue;
            float yOff = m.Variant == LabMonsterAgent.MutantVariant.TitanJuggernaut ? 2.65f : 1.95f;
            Vector3 p = m.transform.position + Vector3.up * yOff;
            InsertNearest(enemySlots, ref count, MaxEnemyArrows, p, (p - viewerPos).sqrMagnitude, maxRangeSq);
        }

        for (int i = 0; i < FlyingCombatDrone.ActiveDrones.Count; i++)
        {
            FlyingCombatDrone d = FlyingCombatDrone.ActiveDrones[i];
            if (d == null || d.IsDestroyed) continue;
            Vector3 p = d.transform.position + Vector3.up * 0.75f;
            InsertNearest(enemySlots, ref count, MaxEnemyArrows, p, (p - viewerPos).sqrMagnitude, maxRangeSq);
        }

        bool flyingHeli = FlyableHelicopterController.ActiveFlyingInstance != null;
        float samRangeSq = flyingHeli ? (195f * 195f) : maxRangeSq;
        for (int i = 0; i < AutomatedSentryTurret.ActiveTurrets.Count; i++)
        {
            AutomatedSentryTurret t = AutomatedSentryTurret.ActiveTurrets[i];
            if (t == null || t.IsDestroyed || t.IsAllied) continue;
            Vector3 p = t.transform.position + Vector3.up * 1.45f;
            float rSq = t.HasAntiAirMissiles ? samRangeSq : maxRangeSq;
            InsertNearest(enemySlots, ref count, MaxEnemyArrows, p, (p - viewerPos).sqrMagnitude, rSq);
        }

        for (int i = 0; i < EnemyAttackHelicopter.ActiveHostileHelis.Count; i++)
        {
            EnemyAttackHelicopter eh = EnemyAttackHelicopter.ActiveHostileHelis[i];
            if (eh == null || eh.IsDestroyed || eh.IsCrashing) continue;
            Vector3 p = eh.GetCenterWorldPos() + Vector3.up * 2.5f;
            InsertNearest(enemySlots, ref count, MaxEnemyArrows, p, (p - viewerPos).sqrMagnitude, 220f * 220f);
        }

        for (int i = 0; i < count; i++)
        {
            DrawThinTargetArrow(cam, viewerPos, enemySlots[i].WorldPos, EnemyArrowCol, 13f, 17f, showDist: false);
        }
    }

    private void DrawPrimaryObjective(ArenaMatchManager mgr, Camera cam, Vector3 viewerPos)
    {
        bool hasObj = false;
        Vector3 objPos = Vector3.zero;

        if (mgr.Mode == MatchMode.Solo && mgr.IsArenaBeaconActive)
        {
            objPos = ArenaMatchManager.ArenaBeaconWorldPos + Vector3.up * 2.0f;
            hasObj = true;
        }
        else if (mgr.Mode == MatchMode.Campaign && mgr.missionController != null)
        {
            hasObj = mgr.missionController.TryGetObjectiveWorldPos(out objPos);
        }
        else if (mgr.Mode == MatchMode.OpenCity && mgr.openCityController != null)
        {
            hasObj = mgr.openCityController.TryGetObjectiveWorldPos(out objPos);
        }
        else if (mgr.Mode == MatchMode.NightStealth && mgr.nightStealthController != null)
        {
            hasObj = mgr.nightStealthController.TryGetObjectiveWorldPos(out objPos);
        }
        else if (mgr.Mode == MatchMode.Survival && mgr.survivalController != null)
        {
            hasObj = mgr.survivalController.TryGetObjectiveWorldPos(out objPos);
        }

        if (hasObj)
        {
            DrawThinTargetArrow(cam, viewerPos, objPos, ObjectiveArrowCol, 16f, 19f, showDist: true);
        }
    }

    private void DrawVehiclesAndCrates(ArenaMatchManager mgr, Camera cam, Vector3 viewerPos)
    {
        bool operatingVehicle =
            (FlyableHelicopterController.ActiveFlyingInstance != null) ||
            (mgr.missionController != null && mgr.missionController.IsPlayerDrivingEscapeCar) ||
            (mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle);

        if (!operatingVehicle)
        {
            int vCount = 0;
            const float vehRangeSq = 55f * 55f;

            for (int i = 0; i < FlyableHelicopterController.ActiveHelicopters.Count; i++)
            {
                FlyableHelicopterController h = FlyableHelicopterController.ActiveHelicopters[i];
                if (h == null || h.IsFlying) continue;
                Vector3 p = h.transform.position + Vector3.up * 3.1f;
                InsertNearest(vehicleSlots, ref vCount, MaxVehicleArrows, p, (p - viewerPos).sqrMagnitude, vehRangeSq);
            }

            for (int i = 0; i < EscapeCarController.ActiveCars.Count; i++)
            {
                EscapeCarController c = EscapeCarController.ActiveCars[i];
                if (c == null || c.IsDriving || !c.IsUnlocked) continue;
                Vector3 p = c.transform.position + Vector3.up * 2.1f;
                InsertNearest(vehicleSlots, ref vCount, MaxVehicleArrows, p, (p - viewerPos).sqrMagnitude, vehRangeSq);
            }

            for (int i = 0; i < vCount; i++)
            {
                DrawThinTargetArrow(cam, viewerPos, vehicleSlots[i].WorldPos, VehicleArrowCol, 13f, 16f, showDist: true);
            }
        }

        int cCount = 0;
        const float crateRangeSq = 28f * 28f;
        for (int i = 0; i < AmmoSupplyCrate.AllCrates.Count; i++)
        {
            AmmoSupplyCrate crate = AmmoSupplyCrate.AllCrates[i];
            if (crate == null || !crate.isActiveAndEnabled || crate.IsLooted) continue;
            Vector3 p = crate.transform.position + Vector3.up * 0.95f;
            InsertNearest(crateSlots, ref cCount, MaxCrateArrows, p, (p - viewerPos).sqrMagnitude, crateRangeSq);
        }

        for (int i = 0; i < cCount; i++)
        {
            DrawThinTargetArrow(cam, viewerPos, crateSlots[i].WorldPos, CrateArrowCol, 12f, 14f, showDist: false);
        }
    }

    private static void InsertNearest(TrackedTarget[] buf, ref int count, int capacity, Vector3 pos, float distSq, float maxDistSq)
    {
        if (distSq > maxDistSq || distSq < 0.25f) return;

        int insertAt = -1;
        if (count < capacity)
        {
            insertAt = count;
            count++;
        }
        else if (distSq < buf[capacity - 1].DistSq)
        {
            insertAt = capacity - 1;
        }
        else
        {
            return;
        }

        while (insertAt > 0 && distSq < buf[insertAt - 1].DistSq)
        {
            buf[insertAt] = buf[insertAt - 1];
            insertAt--;
        }
        buf[insertAt] = new TrackedTarget { WorldPos = pos, DistSq = distSq };
    }

    private void DrawThinTargetArrow(
        Camera cam,
        Vector3 viewerPos,
        Vector3 worldPos,
        Color color,
        float onScreenSize,
        float ringArrowSize,
        bool showDist)
    {
        Vector3 sp = cam.WorldToScreenPoint(worldPos);
        float w = Screen.width;
        float h = Screen.height;
        float cx = w * 0.5f;
        float cy = h * 0.5f;

        float sx = sp.x;
        float sy = h - sp.y;
        bool inFront = sp.z > 0.05f;
        bool insideScreen = inFront && sx >= 48f && sx <= w - 48f && sy >= 44f && sy <= h - 64f;

        if (insideScreen)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(sx - onScreenSize * 0.5f, sy - onScreenSize, onScreenSize, onScreenSize), thinDownChevronTex);
            if (showDist)
            {
                float d = Vector3.Distance(viewerPos, worldPos);
                if (d >= 3f)
                {
                    distLabelStyle.normal.textColor = new Color(color.r, color.g, color.b, 0.95f);
                    GUI.Label(new Rect(sx - 24f, sy - onScreenSize - 15f, 48f, 15f), GetDistLabel(d), distLabelStyle);
                }
            }
            return;
        }

        // Kamera ortida yoki ekran chetidan tashqarida bo'lsa — markaziy halqada yo'nalish strelkasi:
        float dx = inFront ? (sx - cx) : (cx - sx);
        float dy = inFront ? (sy - cy) : (cy - sy);
        if (!inFront && Mathf.Abs(dy) < 10f) dy = 40f;

        float mag = Mathf.Sqrt(dx * dx + dy * dy);
        if (mag < 0.001f) { dx = 0f; dy = -1f; mag = 1f; }
        float nx = dx / mag;
        float ny = dy / mag;

        float ringRadius = Mathf.Min(w, h) * 0.34f;
        float px = cx + nx * ringRadius;
        float py = cy + ny * ringRadius;
        float angleDeg = Mathf.Atan2(nx, -ny) * Mathf.Rad2Deg;

        Matrix4x4 prevMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angleDeg, new Vector2(px, py));
        GUI.color = color;
        GUI.DrawTexture(new Rect(px - ringArrowSize * 0.5f, py - ringArrowSize * 0.5f, ringArrowSize, ringArrowSize), thinArrowUpTex);
        GUI.matrix = prevMatrix;

        if (showDist)
        {
            float d = Vector3.Distance(viewerPos, worldPos);
            distLabelStyle.normal.textColor = new Color(color.r, color.g, color.b, 0.95f);
            GUI.Label(new Rect(px - nx * 18f - 22f, py - ny * 18f - 8f, 44f, 16f), GetDistLabel(d), distLabelStyle);
        }
    }
}
