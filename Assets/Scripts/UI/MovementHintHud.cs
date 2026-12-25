using UnityEngine;

/// <summary>
/// Yengil boshqaruv yordamchisi, jonli FPS/o'q ko'rsatkichi va nishon crosshair (Zero-GC OnGUI).
/// Matn faqat qiymat o'zgarganda yangilanadi.
/// </summary>
public class MovementHintHud : MonoBehaviour
{
    public PlayerMovement playerMovement;
    public PlayerCameraRig cameraRig;
    public FpsWeaponController fpsWeapon;
    public StealthTakedownController stealthTakedown;
    public DoorInteractionController doorInteraction;
    public AmmoScavengeController ammoScavenge;

    private const string ControlsText = "WASD/Shift: Harakat | C: Cho'kkalash | F: Fonar | E: Eshik/O'q olish | R: O'qlash | Esc";
    private const string TakedownPromptText = "[F]  YASHIRIN O'LDIRISH";
    private const string OpenDoorPromptText = "[E]  ESHIKNI OCHISH";
    private const string CloseDoorPromptText = "[E]  ESHIKNI YOPISH";

    private Texture2D solidTex;
    private Texture2D scopeOverlayTex;
    private GUIStyle titleStyle;
    private GUIStyle statusStyle;
    private GUIStyle controlsStyle;
    private GUIStyle ammoStyle;
    private GUIStyle ammoBigStyle;
    private GUIStyle ammoReserveStyle;
    private GUIStyle weaponLabelStyle;
    private GUIStyle hotbarStyle;
    private GUIStyle takedownPromptStyle;
    private GUIStyle doorPromptStyle;

    private string cachedStatus = "FPS: --  |  1-shaxs  |  Tezlik: 0.0 m/s  |  Holat: Turish";
    private string cachedAmmo = "M16A3 AUTO  |  30 / 30";
    private string cachedMagText = "30";
    private string cachedReserveText = "/ 30";
    private string lastWeaponName = string.Empty;
    private WeaponPickup lastFocusedPickup;
    private string cachedPickupPrompt = string.Empty;
    private readonly WeaponId[] cachedSlotIds = { (WeaponId)(-1), (WeaponId)(-1), (WeaponId)(-1), (WeaponId)(-1) };
    private readonly string[] cachedSlotLabels = new string[4];
    private int lastAmmo = -1;
    private int lastReserve = -1;
    private int lastSlot = -1;
    private bool lastReloading;
    private bool isAmmoEmpty;
    private int frameCounter;
    private float sampleTimer;

    private float crosshairGap = 10f;
    private float crosshairAlpha = 0.90f;
    private float crosshairWalkPhase;
    private float crosshairLandKick;
    private float crosshairSwayX;
    private float crosshairSwayY;
    private bool wasPlayerGrounded = true;

    void Start()
    {
        if (playerMovement == null)
        {
            playerMovement = GetComponent<PlayerMovement>();
            if (playerMovement == null) playerMovement = FindAnyObjectByType<PlayerMovement>();
        }

        if (cameraRig == null)
        {
            cameraRig = GetComponent<PlayerCameraRig>();
            if (cameraRig == null) cameraRig = FindAnyObjectByType<PlayerCameraRig>();
        }

        solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        solidTex.SetPixel(0, 0, Color.white);
        solidTex.Apply();
    }

    void Update()
    {
        if (fpsWeapon != null)
        {
            if (fpsWeapon.CurrentAmmo != lastAmmo ||
                fpsWeapon.CurrentReserveAmmo != lastReserve ||
                fpsWeapon.IsReloading != lastReloading ||
                fpsWeapon.ActiveSlotIndex != lastSlot ||
                !string.Equals(fpsWeapon.weaponName, lastWeaponName, System.StringComparison.Ordinal))
            {
                lastAmmo = fpsWeapon.CurrentAmmo;
                lastReserve = fpsWeapon.CurrentReserveAmmo;
                lastReloading = fpsWeapon.IsReloading;
                lastSlot = fpsWeapon.ActiveSlotIndex;
                lastWeaponName = fpsWeapon.weaponName;
                isAmmoEmpty = !fpsWeapon.IsHolstered && lastAmmo <= 0 && lastReserve <= 0;

                if (fpsWeapon.IsHolstered)
                {
                    cachedAmmo = fpsWeapon.weaponName;
                    cachedMagText = fpsWeapon.IsKnifeEquipped ? "TIG'" : "--";
                    cachedReserveText = string.Empty;
                }
                else if (lastReloading)
                {
                    cachedAmmo = $"{fpsWeapon.weaponName}  |  {lastAmmo} / {lastReserve}";
                    cachedMagText = lastAmmo.ToString();
                    cachedReserveText = $"/ {lastReserve}";
                }
                else if (isAmmoEmpty)
                {
                    cachedAmmo = $"{fpsWeapon.weaponName}  |  O'Q TUGADI!";
                    cachedMagText = "0";
                    cachedReserveText = $"/ 0";
                }
                else
                {
                    cachedAmmo = $"{fpsWeapon.weaponName}  |  {lastAmmo} / {lastReserve}";
                    cachedMagText = lastAmmo.ToString();
                    cachedReserveText = $"/ {lastReserve}";
                }
            }

            // URP cam.Render() OnGUI ichida emas, faqat Update ichida ruxsat etiladi:
            if (!IsOperatingVehicle())
            {
                WeaponHudIconGenerator.GetWeaponIcon(fpsWeapon.ActiveWeaponId, true);
            }

            WeaponPickup currentPickup = (IsOperatingVehicle() || !fpsWeapon.InputEnabled) ? null : fpsWeapon.FocusedPickup;
            if (currentPickup != lastFocusedPickup)
            {
                lastFocusedPickup = currentPickup;
                if (lastFocusedPickup != null)
                {
                    WeaponSpec spec = WeaponCatalog.Get(lastFocusedPickup.weaponId);
                    cachedPickupPrompt = $"[E]  {spec.DisplayName}";
                }
                else
                {
                    cachedPickupPrompt = string.Empty;
                }
            }
        }

        UpdateDynamicCrosshair(Mathf.Min(Time.deltaTime, 0.05f));

        frameCounter++;
        sampleTimer += Time.unscaledDeltaTime;

        if (sampleTimer < 0.35f) return;

        int fps = Mathf.RoundToInt(frameCounter / Mathf.Max(0.001f, sampleTimer));
        frameCounter = 0;
        sampleTimer = 0f;

        float speed = playerMovement != null ? playerMovement.CurrentSpeed : 0f;
        string camMode = (cameraRig != null && cameraRig.IsFirstPerson) ? "1-shaxs" : "3-shaxs";
        string aimTag = (playerMovement != null && playerMovement.IsAiming) ? " (Nishon)" : "";
        string state = GetStateLabel();
        cachedStatus = $"FPS: {fps}  |  {camMode}{aimTag}  |  Tezlik: {speed:F1} m/s  |  Holat: {state}";
    }

    private string GetStateLabel()
    {
        if (playerMovement == null) return "Turish";
        if (!playerMovement.IsGrounded) return "Havoda";
        if (playerMovement.IsCrouching) return "Cho'kkalash";
        if (playerMovement.IsSprinting) return "Yugurish";
        if (playerMovement.IsMoving) return "Yurish";
        return "Turish";
    }

    void OnDestroy()
    {
        if (solidTex != null) Destroy(solidTex);
        if (scopeOverlayTex != null) Destroy(scopeOverlayTex);
    }

    private void EnsureStyles()
    {
        if (statusStyle != null) return;

        statusStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        statusStyle.normal.textColor = new Color(0.96f, 0.78f, 0.30f);

        controlsStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft
        };
        controlsStyle.normal.textColor = new Color(0.86f, 0.90f, 0.94f);

        ammoStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        ammoStyle.normal.textColor = new Color(1.0f, 0.88f, 0.45f);

        ammoBigStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };
        ammoBigStyle.normal.textColor = new Color(1.0f, 0.90f, 0.48f);

        ammoReserveStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        ammoReserveStyle.normal.textColor = new Color(0.76f, 0.82f, 0.88f);

        weaponLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        weaponLabelStyle.normal.textColor = new Color(0.88f, 0.93f, 0.98f);

        hotbarStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        hotbarStyle.normal.textColor = Color.white;

        takedownPromptStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        takedownPromptStyle.normal.textColor = new Color(1.0f, 0.30f, 0.24f);

        doorPromptStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        doorPromptStyle.normal.textColor = new Color(0.24f, 0.94f, 1.0f);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || solidTex == null) return;
        if (ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.IsOverlayOpen) return;
        EnsureStyles();

        bool drivingCar = fpsWeapon != null && fpsWeapon.SuppressViewmodel;
        if (!drivingCar)
        {
            DrawCrosshair();
            DrawPickupPrompt();
            DrawAmmoHud();
        }
    }

    private bool IsOperatingVehicle()
    {
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null)
        {
            if (mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle) return true;
            if (mgr.missionController != null && mgr.missionController.IsPlayerDrivingEscapeCar) return true;
        }
        if (fpsWeapon != null && (!fpsWeapon.gameObject.activeInHierarchy || !fpsWeapon.InputEnabled)) return true;
        return false;
    }

    private void DrawLootPrompt()
    {
        if (ammoScavenge == null || IsOperatingVehicle()) return;

        if (!string.IsNullOrEmpty(ammoScavenge.PickupToastText) && ammoScavenge.PickupToastTimer > 0f)
        {
            const float tw = 240f;
            const float th = 30f;
            float tx = (Screen.width - tw) * 0.5f;
            float ty = Screen.height * 0.5f - 78f;

            GUI.color = new Color(0.05f, 0.14f, 0.08f, 0.86f);
            GUI.DrawTexture(new Rect(tx, ty, tw, th), solidTex);
            GUI.color = Color.white;
            ammoStyle.normal.textColor = new Color(0.35f, 0.96f, 0.52f);
            GUI.Label(new Rect(tx, ty + 2f, tw, th - 4f), ammoScavenge.PickupToastText, ammoStyle);
            ammoStyle.normal.textColor = new Color(1.0f, 0.88f, 0.45f);
        }

        if (stealthTakedown != null && (stealthTakedown.CurrentTarget != null || stealthTakedown.IsPerformingTakedown))
        {
            return;
        }
        if ((fpsWeapon != null && fpsWeapon.FocusedPickup != null) ||
            (doorInteraction != null && doorInteraction.FocusedDoor != null))
        {
            return;
        }
        if (string.IsNullOrEmpty(ammoScavenge.FocusedLootPrompt)) return;

        const float w = 320f;
        const float h = 32f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f + 44f;

        GUI.color = new Color(0.06f, 0.09f, 0.06f, 0.88f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.32f, 0.92f, 0.45f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;

        ammoStyle.normal.textColor = new Color(0.75f, 0.98f, 0.78f);
        GUI.Label(new Rect(x, y + 2f, w, h - 4f), ammoScavenge.FocusedLootPrompt, ammoStyle);
        ammoStyle.normal.textColor = new Color(1.0f, 0.88f, 0.45f);
    }

    private void DrawPickupPrompt()
    {
        if (IsOperatingVehicle())
        {
            return;
        }
        if (stealthTakedown != null && (stealthTakedown.CurrentTarget != null || stealthTakedown.IsPerformingTakedown))
        {
            return;
        }
        if (fpsWeapon == null || fpsWeapon.FocusedPickup == null || string.IsNullOrEmpty(cachedPickupPrompt))
        {
            return;
        }

        const float w = 220f;
        const float h = 28f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f + 46f;

        GUI.color = new Color(0.04f, 0.09f, 0.12f, 0.88f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(1.0f, 0.78f, 0.22f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x, y + 2f, w, h - 4f), cachedPickupPrompt, ammoStyle);
    }

    private void DrawStealthTakedownPrompt()
    {
        if (IsOperatingVehicle()) return;
        if (stealthTakedown == null || stealthTakedown.CurrentTarget == null || stealthTakedown.IsPerformingTakedown)
        {
            return;
        }

        const float w = 260f;
        const float h = 34f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f + 44f;

        GUI.color = new Color(0.06f, 0.03f, 0.04f, 0.85f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.95f, 0.20f, 0.18f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x, y + 3f, w, h - 4f), TakedownPromptText, takedownPromptStyle);
    }

    private void DrawDoorPrompt()
    {
        if (IsOperatingVehicle()) return;
        if (stealthTakedown != null && (stealthTakedown.CurrentTarget != null || stealthTakedown.IsPerformingTakedown))
        {
            return;
        }
        if (doorInteraction == null || doorInteraction.FocusedDoor == null)
        {
            return;
        }

        const float w = 230f;
        const float h = 32f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f + 44f;

        GUI.color = new Color(0.03f, 0.09f, 0.14f, 0.85f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.20f, 0.90f, 1.0f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;

        string prompt = doorInteraction.FocusedDoor.IsOpen ? CloseDoorPromptText : OpenDoorPromptText;
        GUI.Label(new Rect(x, y + 2f, w, h - 4f), prompt, doorPromptStyle);
    }

    private void DrawWeaponHotbar()
    {
        if (fpsWeapon == null || cameraRig == null || !cameraRig.IsFirstPerson) return;

        int count = fpsWeapon.VisibleSlotCount;
        bool compact = Screen.width < 980;
        float slotW = compact ? 86f : 108f;
        float slotH = compact ? 44f : 50f;
        float gap = compact ? 6f : 8f;
        float totalW = count * slotW + (count - 1) * gap;
        float ammoBoxW = Screen.width < 1000 ? 292f : 352f;
        float ammoLeftX = Screen.width - ammoBoxW - 18f;
        float startX = Mathf.Min((Screen.width - totalW) * 0.5f, ammoLeftX - totalW - 10f);
        startX = Mathf.Max(205f, startX);
        float y = Screen.height - slotH - 18f;

        for (int i = 0; i < count; i++)
        {
            bool active = fpsWeapon.ActiveSlotIndex == i;
            float sx = startX + i * (slotW + gap);

            GUI.color = active ? new Color(0.08f, 0.22f, 0.34f, 0.92f) : new Color(0.03f, 0.07f, 0.13f, 0.76f);
            GUI.DrawTexture(new Rect(sx, y, slotW, slotH), solidTex);

            GUI.color = active ? new Color(0.22f, 0.92f, 1.0f, 0.95f) : new Color(0.25f, 0.35f, 0.45f, 0.55f);
            GUI.DrawTexture(new Rect(sx, y, slotW, active ? 3f : 1.5f), solidTex);

            WeaponId slotId = fpsWeapon.GetSlotWeaponId(i);
            Texture2D slotIcon = WeaponHudIconGenerator.GetWeaponIcon(slotId);
            if (slotIcon != null)
            {
                GUI.color = active ? Color.white : new Color(0.85f, 0.88f, 0.92f, 0.72f);
                float iconH = compact ? 20f : 24f;
                GUI.DrawTexture(new Rect(sx + 8f, y + 4f, slotW - 16f, iconH), slotIcon, ScaleMode.ScaleToFit, true);
            }

            GUI.color = Color.white;
            if (i < cachedSlotLabels.Length && (cachedSlotIds[i] != slotId || cachedSlotLabels[i] == null))
            {
                cachedSlotIds[i] = slotId;
                cachedSlotLabels[i] = $"[{i + 1}] {fpsWeapon.GetSlotShortName(i)}";
            }
            bool isEmpty = slotId == WeaponId.None;
            hotbarStyle.normal.textColor = active
                ? new Color(1.0f, 0.88f, 0.45f)
                : (isEmpty ? new Color(0.45f, 0.52f, 0.60f) : new Color(0.75f, 0.82f, 0.90f));
            string label = i < cachedSlotLabels.Length ? cachedSlotLabels[i] : string.Empty;
            GUI.Label(new Rect(sx + 4f, y + (compact ? 24f : 29f), slotW - 8f, 18f), label, hotbarStyle);
        }
    }

    private void DrawAmmoHud()
    {
        if (fpsWeapon == null || cameraRig == null || !cameraRig.IsFirstPerson) return;

        bool compact = Screen.width < 1000;
        float boxW = compact ? 292f : 352f;
        const float boxH = 92f;
        float bx = Screen.width - boxW - 18f;
        float by = Screen.height - boxH - 18f;

        GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.84f);
        GUI.DrawTexture(new Rect(bx, by, boxW, boxH), solidTex);
        GUI.color = isAmmoEmpty ? new Color(0.95f, 0.22f, 0.20f, 0.95f) : new Color(1.0f, 0.72f, 0.25f, 0.92f);
        GUI.DrawTexture(new Rect(bx + boxW - 3.5f, by, 3.5f, boxH), solidTex);

        // Chap tarafda qurolning haqiqiy 3D rasmi uchun vitrina foni:
        float iconAreaW = boxW * 0.44f;
        Rect showcaseRect = new Rect(bx + 10f, by + 8f, iconAreaW, 56f);
        GUI.color = new Color(0.12f, 0.17f, 0.24f, 0.72f);
        GUI.DrawTexture(showcaseRect, solidTex);
        GUI.color = new Color(0.28f, 0.42f, 0.55f, 0.40f);
        GUI.DrawTexture(new Rect(showcaseRect.x, showcaseRect.yMax - 1f, showcaseRect.width, 1f), solidTex);

        Texture2D gunIcon = WeaponHudIconGenerator.GetWeaponIcon(fpsWeapon.ActiveWeaponId);
        if (gunIcon != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(showcaseRect.x + 4f, showcaseRect.y + 3f, showcaseRect.width - 8f, showcaseRect.height - 6f), gunIcon, ScaleMode.ScaleToFit, true);
        }

        GUI.color = Color.white;
        GUI.Label(new Rect(bx + 10f, by + 66f, iconAreaW, 20f), fpsWeapon.weaponName, weaponLabelStyle);

        // O'ng tarafda o'q soni va haqiqiy o'q / gilza ikonkalari:
        float rightX = bx + 18f + iconAreaW;
        float rightW = boxW - iconAreaW - 28f;

        if (fpsWeapon.IsHolstered)
        {
            ammoBigStyle.normal.textColor = new Color(0.32f, 0.92f, 1.0f);
            GUI.Label(new Rect(rightX, by + 26f, rightW - 8f, 34f), cachedMagText, ammoBigStyle);
            ammoBigStyle.normal.textColor = new Color(1.0f, 0.90f, 0.48f);
            GUI.color = Color.white;
            return;
        }

        {
            Color magCol = fpsWeapon.IsReloading
                ? new Color(1.0f, 0.86f, 0.42f, 0.55f)
                : (isAmmoEmpty
                    ? new Color(1.0f, 0.34f, 0.30f)
                    : (fpsWeapon.CurrentAmmo <= Mathf.Max(2, fpsWeapon.ActiveMagazineSize / 4)
                        ? new Color(1.0f, 0.56f, 0.22f)
                        : new Color(1.0f, 0.90f, 0.48f)));
            ammoBigStyle.normal.textColor = magCol;
            float numSplit = rightW * 0.52f;
            GUI.Label(new Rect(rightX, by + 6f, numSplit, 32f), cachedMagText, ammoBigStyle);
            GUI.Label(new Rect(rightX + numSplit + 4f, by + 12f, rightW - numSplit - 4f, 24f), cachedReserveText, ammoReserveStyle);
        }

        DrawBulletStrip(rightX, by + 44f, rightW, 40f);
        GUI.color = Color.white;
    }

    private void DrawBulletStrip(float x, float y, float w, float h)
    {
        bool isShotgun = fpsWeapon.ActiveWeaponId == WeaponId.Saiga;
        Texture2D roundTex = isShotgun
            ? WeaponHudIconGenerator.GetShotgunShellTexture()
            : WeaponHudIconGenerator.GetRifleBulletTexture();
        if (roundTex == null) return;

        int magCap = Mathf.Clamp(fpsWeapon.ActiveMagazineSize, 1, 30);
        int loaded = Mathf.Clamp(fpsWeapon.CurrentAmmo, 0, magCap);
        bool lowAmmo = !isAmmoEmpty && loaded <= Mathf.Max(2, magCap / 4);
        Color activeTint = lowAmmo ? new Color(1.0f, 0.72f, 0.45f, 1.0f) : Color.white;
        Color emptyTint = new Color(0.32f, 0.38f, 0.46f, 0.22f);

        if (isShotgun || magCap <= 15)
        {
            float itemW = isShotgun ? Mathf.Min(15f, (w - (magCap - 1) * 4f) / magCap) : Mathf.Min(9f, (w - (magCap - 1) * 2f) / magCap);
            float gap = isShotgun ? 4.5f : 2.0f;
            float itemH = isShotgun ? 34f : 32f;
            float startY = y + (h - itemH) * 0.5f;

            for (int i = 0; i < magCap; i++)
            {
                GUI.color = i < loaded ? activeTint : emptyTint;
                GUI.DrawTexture(new Rect(x + i * (itemW + gap), startY, itemW, itemH), roundTex, ScaleMode.ScaleToFit, true);
            }
        }
        else
        {
            const int perRow = 15;
            float gapX = 2.0f;
            float itemW = Mathf.Min(8.5f, (w - (perRow - 1) * gapX) / perRow);
            const float itemH = 18f;
            const float gapY = 3f;

            for (int i = 0; i < magCap; i++)
            {
                int row = i / perRow;
                int col = i % perRow;
                GUI.color = i < loaded ? activeTint : emptyTint;
                GUI.DrawTexture(new Rect(x + col * (itemW + gapX), y + row * (itemH + gapY), itemW, itemH), roundTex, ScaleMode.ScaleToFit, true);
            }
        }

        GUI.color = Color.white;
    }

    private void UpdateDynamicCrosshair(float dt)
    {
        if (dt <= 0f) return;

        float baseGap = 9f;
        if (fpsWeapon != null)
        {
            switch (fpsWeapon.ActiveWeaponId)
            {
                case WeaponId.TacticalPistol: baseGap = 7.5f; break;
                case WeaponId.M16A3:
                case WeaponId.ACR: baseGap = 10.0f; break;
                case WeaponId.AK74M: baseGap = 11.0f; break;
                case WeaponId.M4DMR: baseGap = 12.0f; break;
                case WeaponId.Saiga: baseGap = 19.0f; break;
                case WeaponId.SniperRifle: baseGap = 22.0f; break;
                default: baseGap = 9.0f; break;
            }
        }

        float moveAdd = 0f;
        float targetAlpha = 0.92f;
        float targetSwayX = 0f;
        float targetSwayY = 0f;

        if (playerMovement != null)
        {
            bool grounded = playerMovement.IsGrounded;
            if (grounded && !wasPlayerGrounded)
            {
                crosshairLandKick = 11f;
            }
            wasPlayerGrounded = grounded;
            crosshairLandKick = Mathf.MoveTowards(crosshairLandKick, 0f, dt * 36f);

            if (!grounded)
            {
                moveAdd += 18f;
            }
            if (playerMovement.IsSliding)
            {
                moveAdd += 14f;
            }
            if (playerMovement.IsTacSprinting)
            {
                moveAdd += 20f;
                targetAlpha = 0.36f;
            }
            else if (playerMovement.IsSprinting)
            {
                moveAdd += 15f;
                targetAlpha = 0.42f;
            }

            if (playerMovement.IsMoving)
            {
                float speed01 = Mathf.Clamp01(playerMovement.CurrentSpeed / Mathf.Max(0.1f, playerMovement.walkSpeed));
                crosshairWalkPhase += dt * (playerMovement.IsCrouching ? 6.8f : 9.6f);
                moveAdd += speed01 * 9.5f + Mathf.Sin(crosshairWalkPhase) * 2.2f * speed01;
                targetSwayX = Mathf.Sin(crosshairWalkPhase * 0.5f) * 2.4f * speed01;
                targetSwayY = Mathf.Abs(Mathf.Cos(crosshairWalkPhase * 0.5f)) * 1.8f * speed01;
            }

            if (playerMovement.IsCrouching && grounded && !playerMovement.IsSliding)
            {
                baseGap *= 0.72f;
                moveAdd *= 0.65f;
            }
        }

        if (fpsWeapon != null && fpsWeapon.IsReloading)
        {
            moveAdd += 6f;
            targetAlpha = Mathf.Min(targetAlpha, 0.42f);
        }

        float fireAdd = fpsWeapon != null ? fpsWeapon.CrosshairRecoilBloom : 0f;
        targetSwayY -= Mathf.Min(fireAdd * 0.14f, 3.5f);

        float ads = fpsWeapon != null ? fpsWeapon.AdsBlend : 0f;
        float targetGap = Mathf.Clamp((baseGap + moveAdd + crosshairLandKick + fireAdd) * (1f - ads * 0.85f), 3f, 54f);
        targetAlpha *= Mathf.Clamp01(1f - ads * 1.45f);

        float gapRate = targetGap > crosshairGap ? 26f : 11f;
        crosshairGap = Mathf.Lerp(crosshairGap, targetGap, 1f - Mathf.Exp(-gapRate * dt));
        crosshairAlpha = Mathf.Lerp(crosshairAlpha, targetAlpha, 1f - Mathf.Exp(-14f * dt));
        crosshairSwayX = Mathf.Lerp(crosshairSwayX, targetSwayX, 1f - Mathf.Exp(-14f * dt));
        crosshairSwayY = Mathf.Lerp(crosshairSwayY, targetSwayY, 1f - Mathf.Exp(-14f * dt));
    }

    private void DrawOutlinedRect(float x, float y, float w, float h, Color fill, Color outline)
    {
        GUI.color = outline;
        GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), solidTex);
        GUI.color = fill;
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
    }

    private void DrawCrosshair()
    {
        bool inFps = cameraRig != null && cameraRig.IsFirstPerson;
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;

        if (inFps && fpsWeapon != null && fpsWeapon.IsSniperScoped)
        {
            DrawSniperScopeOverlay(cx, cy);
            return;
        }

        if (inFps && fpsWeapon != null && fpsWeapon.HitMarkerTimer > 0f)
        {
            float hmAlpha = Mathf.Clamp01(fpsWeapon.HitMarkerTimer / 0.14f);
            Color hmCol = new Color(1.0f, 0.32f, 0.22f, hmAlpha * 0.92f);
            GUI.color = hmCol;
            const float hmOff = 8f;
            const float hmLen = 5f;
            GUI.DrawTexture(new Rect(cx - hmOff - hmLen, cy - 1f, hmLen, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx + hmOff, cy - 1f, hmLen, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx - 1f, cy - hmOff - hmLen, 2f, hmLen), solidTex);
            GUI.DrawTexture(new Rect(cx - 1f, cy + hmOff, 2f, hmLen), solidTex);
            GUI.color = Color.white;
        }

        if (inFps && fpsWeapon != null && fpsWeapon.IsAiming && fpsWeapon.AdsBlend >= 0.75f)
        {
            return;
        }

        if (inFps && fpsWeapon != null && (fpsWeapon.IsKnifeEquipped || fpsWeapon.IsEmptyHands))
        {
            DrawOutlinedRect(cx - 1.5f, cy - 1.5f, 3f, 3f, new Color(1f, 1f, 1f, 0.85f), new Color(0f, 0f, 0f, 0.45f));
            GUI.color = Color.white;
            return;
        }

        bool aimingTps = !inFps && playerMovement != null && playerMovement.IsAiming;

        if (inFps || aimingTps)
        {
            float gap = crosshairGap;
            bool isShotgun = inFps && fpsWeapon != null && fpsWeapon.ActiveWeaponId == WeaponId.Saiga;
            float len = isShotgun ? 8f : 10f;
            float thick = isShotgun ? 2.5f : 2f;

            Color baseCol = inFps ? new Color(1f, 1f, 1f, 1f) : new Color(0.25f, 0.95f, 1.0f, 1f);

            if (crosshairAlpha > 0.03f)
            {
                float sx = cx + crosshairSwayX;
                float sy = cy + crosshairSwayY;
                Color tickCol = new Color(baseCol.r, baseCol.g, baseCol.b, crosshairAlpha);
                Color tickOutline = new Color(0f, 0f, 0f, crosshairAlpha * 0.55f);

                DrawOutlinedRect(sx - gap - len, sy - thick * 0.5f, len, thick, tickCol, tickOutline);
                DrawOutlinedRect(sx + gap, sy - thick * 0.5f, len, thick, tickCol, tickOutline);
                DrawOutlinedRect(sx - thick * 0.5f, sy - gap - len, thick, len, tickCol, tickOutline);
                DrawOutlinedRect(sx - thick * 0.5f, sy + gap, thick, len, tickCol, tickOutline);

                if (isShotgun)
                {
                    float tip = 4f;
                    DrawOutlinedRect(sx - gap - len, sy - tip * 0.5f, thick, tip, tickCol, tickOutline);
                    DrawOutlinedRect(sx + gap + len - thick, sy - tip * 0.5f, thick, tip, tickCol, tickOutline);
                }
            }
        }
        else
        {
            DrawOutlinedRect(cx - 1.5f, cy - 1.5f, 3f, 3f, new Color(1f, 1f, 1f, 0.55f), new Color(0f, 0f, 0f, 0.35f));
        }

        GUI.color = Color.white;
    }

    private void DrawSniperScopeOverlay(float cx, float cy)
    {
        EnsureScopeOverlayTexture();

        float diameter = Screen.height * 0.96f;
        float radius = diameter * 0.5f;
        float leftEdge = cx - radius;
        float rightEdge = cx + radius;
        float topEdge = cy - radius;
        float bottomEdge = cy + radius;

        GUI.color = Color.black;
        if (leftEdge > 0f) GUI.DrawTexture(new Rect(0f, 0f, leftEdge + 1f, Screen.height), solidTex);
        if (rightEdge < Screen.width) GUI.DrawTexture(new Rect(rightEdge - 1f, 0f, Screen.width - rightEdge + 2f, Screen.height), solidTex);
        if (topEdge > 0f) GUI.DrawTexture(new Rect(leftEdge, 0f, diameter, topEdge + 1f), solidTex);
        if (bottomEdge < Screen.height) GUI.DrawTexture(new Rect(leftEdge, bottomEdge - 1f, diameter, Screen.height - bottomEdge + 2f), solidTex);

        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(leftEdge, topEdge, diameter, diameter), scopeOverlayTex);

        // Yupqa qora optik to'r (Mil-Dot) va markaziy qizil nuqta:
        float lensR = radius * 0.90f;
        GUI.color = new Color(0.04f, 0.05f, 0.07f, 0.95f);
        GUI.DrawTexture(new Rect(cx - lensR, cy - 0.75f, lensR * 2f, 1.5f), solidTex);
        GUI.DrawTexture(new Rect(cx - 0.75f, cy - lensR, 1.5f, lensR * 2f), solidTex);

        // Qalin tashqi tayanch ustunlar (Call of Duty stadia chiziqlari):
        float postInner = lensR * 0.42f;
        float postLen = lensR - postInner;
        GUI.DrawTexture(new Rect(cx - lensR, cy - 2.5f, postLen, 5f), solidTex);
        GUI.DrawTexture(new Rect(cx + postInner, cy - 2.5f, postLen, 5f), solidTex);
        GUI.DrawTexture(new Rect(cx - 2.5f, cy + postInner, 5f, postLen), solidTex);

        // Mil-Dot masofa belgilari:
        float step = postInner * 0.25f;
        for (int i = 1; i <= 3; i++)
        {
            float d = step * i;
            GUI.DrawTexture(new Rect(cx - d - 1f, cy - 4f, 2f, 8f), solidTex);
            GUI.DrawTexture(new Rect(cx + d - 1f, cy - 4f, 2f, 8f), solidTex);
            GUI.DrawTexture(new Rect(cx - 4f, cy - d - 1f, 8f, 2f), solidTex);
            GUI.DrawTexture(new Rect(cx - 4f, cy + d - 1f, 8f, 2f), solidTex);
        }

        // Qizil yorug'lik markaziy nuqta:
        GUI.color = new Color(1.0f, 0.14f, 0.10f, 0.96f);
        GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), solidTex);

        GUI.color = Color.white;
    }

    private void EnsureScopeOverlayTexture()
    {
        if (scopeOverlayTex != null) return;
        const int size = 512;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        tex.name = "CoDSniperScopeOverlay";
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[size * size];
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r >= 0.93f)
                {
                    px[y * size + x] = new Color32(0, 0, 0, 255);
                }
                else if (r >= 0.89f)
                {
                    float rim = (r - 0.89f) / 0.04f;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Lerp(210f, 255f, rim));
                    px[y * size + x] = new Color32(10, 14, 20, a);
                }
                else if (r >= 0.80f)
                {
                    float vig = (r - 0.80f) / 0.09f;
                    byte a = (byte)Mathf.RoundToInt(vig * vig * 155f);
                    px[y * size + x] = new Color32(0, 4, 10, a);
                }
                else
                {
                    px[y * size + x] = new Color32(0, 0, 0, 0);
                }
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        scopeOverlayTex = tex;
    }
}
