using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PvP Arena Deathmatch menyusi, LAN xona qidiruvi, Hitmarker, Kill Feed, HP/Shield va Tab Scoreboard (OnGUI).
/// </summary>
public class ArenaLobbyHud : MonoBehaviour
{
    public ArenaMatchManager matchManager;
    public ArenaNetSession netSession;

    private string playerNameInput = "Askar_1";
    private string joinIpInput = "127.0.0.1";
    private string cachedHostIps = "";
    // Zero-GC HUD keshi (matn faqat qiymat o'zgarganda quriladi):
    private int cachedStimN = -1;
    private string cachedStimText = "[Q] x0";
    private int cachedGrenadeDistDec = -1;
    private string cachedGrenadeWarnText = string.Empty;
    private bool showSettingsPanel;
    private int lobbyTab; // 0 = Kampaniya (1->2->3), 1 = Arena / LAN PvP, 2 = Sozlamalar
    private int selectedStageIndex; // 0 = Arena, 1 = Metro, 2 = Shahar
    private readonly float[] cardHoverT = new float[3];
    private float lobbyLastGuiTime;
    private Texture2D[] stageArtTex;
    private Texture2D topBarTex;
    private Texture2D cardGradTex;
    private Texture2D dangerBtnTex;
    private Texture2D dangerBtnHoverTex;
    private GUIStyle heroTitleStyle;
    private GUIStyle cardTitleStyle;
    private GUIStyle cardDescStyle;
    private GUIStyle arrowStyle;
    private GUIStyle dangerBtnStyle;
    private GUIStyle cardStepSelectedStyle;
    private GUIStyle cardStepIdleStyle;
    private GUIStyle cardTagStyle;
    private GUIStyle posterTitleStyle;
    private GUIStyle posterShadowStyle;
    private GUIStyle posterSubStyle;
    private GUIStyle posterPlayPillStyle;

    private Texture2D solidTex;
    private Texture2D bgScrimTex;
    private Texture2D panelTex;
    private Texture2D subPanelTex;
    private Texture2D btnNormalTex;
    private Texture2D btnHoverTex;
    private Texture2D btnActiveTex;
    private Texture2D btnPrimaryNormalTex;
    private Texture2D btnPrimaryHoverTex;
    private Texture2D btnPrimaryActiveTex;
    private Texture2D inputTex;
    private GUIStyle titleStyle;
    private GUIStyle labelStyle;
    private GUIStyle smallStyle;
    private GUIStyle leftSmallStyle;
    private GUIStyle sectionStyle;
    private GUIStyle badgeStyle;
    private GUIStyle metaStyle;
    private GUIStyle primaryBtnStyle;
    private GUIStyle secondaryBtnStyle;
    private GUIStyle selectedBtnStyle;
    private GUIStyle inputStyle;
    private GUIStyle bannerStyle;
    private GUIStyle feedStyle;

    void Start()
    {
        if (matchManager == null) matchManager = GetComponent<ArenaMatchManager>();
        if (netSession == null) netSession = GetComponent<ArenaNetSession>();

        solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        solidTex.SetPixel(0, 0, Color.white);
        solidTex.Apply();

        BuildUiTextures();
        stageArtTex = new Texture2D[3];
        stageArtTex[0] = Resources.Load<Texture2D>("LoadingScreens/loading_arena");
        stageArtTex[1] = Resources.Load<Texture2D>("LoadingScreens/loading_metro");
        stageArtTex[2] = Resources.Load<Texture2D>("LoadingScreens/loading_opencity");
        cachedHostIps = ArenaNetSession.GetLocalIPv4Summary();
        GameSettingsAndSave.EnsureLoaded();
        playerNameInput = GameSettingsAndSave.PlayerCallsign;
    }

    void OnDestroy()
    {
        if (solidTex != null) Destroy(solidTex);
        if (bgScrimTex != null) Destroy(bgScrimTex);
        if (panelTex != null) Destroy(panelTex);
        if (subPanelTex != null) Destroy(subPanelTex);
        if (btnNormalTex != null) Destroy(btnNormalTex);
        if (btnHoverTex != null) Destroy(btnHoverTex);
        if (btnActiveTex != null) Destroy(btnActiveTex);
        if (btnPrimaryNormalTex != null) Destroy(btnPrimaryNormalTex);
        if (btnPrimaryHoverTex != null) Destroy(btnPrimaryHoverTex);
        if (btnPrimaryActiveTex != null) Destroy(btnPrimaryActiveTex);
        if (inputTex != null) Destroy(inputTex);
        if (topBarTex != null) Destroy(topBarTex);
        if (cardGradTex != null) Destroy(cardGradTex);
        if (dangerBtnTex != null) Destroy(dangerBtnTex);
        if (dangerBtnHoverTex != null) Destroy(dangerBtnHoverTex);
    }

    private void BuildUiTextures()
    {
        bgScrimTex = new Texture2D(1, 64, TextureFormat.RGBA32, false);
        bgScrimTex.wrapMode = TextureWrapMode.Clamp;
        Color32[] scrimCols = new Color32[64];
        for (int i = 0; i < 64; i++)
        {
            float t = i / 63f;
            float alpha = Mathf.Lerp(0.56f, 0.24f, t);
            scrimCols[i] = new Color(0.04f, 0.05f, 0.07f, alpha);
        }
        bgScrimTex.SetPixels32(scrimCols);
        bgScrimTex.Apply();

        panelTex = CreateBorderedBoxTex(16, 16, new Color(0.085f, 0.095f, 0.115f, 0.94f), new Color(0.24f, 0.27f, 0.32f, 0.90f), new Color(0.14f, 0.16f, 0.19f, 0.95f));
        subPanelTex = CreateBorderedBoxTex(16, 16, new Color(0.058f, 0.066f, 0.082f, 0.92f), new Color(0.19f, 0.22f, 0.26f, 0.85f), new Color(0.11f, 0.125f, 0.15f, 0.90f));
        inputTex = CreateBorderedBoxTex(12, 12, new Color(0.038f, 0.044f, 0.056f, 0.98f), new Color(0.26f, 0.29f, 0.34f, 0.95f), new Color(0.07f, 0.08f, 0.10f, 0.98f));

        btnNormalTex = CreateButtonTex(new Color(0.15f, 0.17f, 0.205f, 0.96f), new Color(0.115f, 0.13f, 0.16f, 0.96f), new Color(0.32f, 0.35f, 0.40f, 0.95f));
        btnHoverTex = CreateButtonTex(new Color(0.22f, 0.245f, 0.285f, 0.98f), new Color(0.16f, 0.18f, 0.22f, 0.98f), new Color(0.92f, 0.72f, 0.24f, 0.95f));
        btnActiveTex = CreateButtonTex(new Color(0.11f, 0.125f, 0.15f, 0.98f), new Color(0.09f, 0.10f, 0.125f, 0.98f), new Color(0.92f, 0.72f, 0.24f, 1.0f));

        btnPrimaryNormalTex = CreateButtonTex(new Color(0.86f, 0.65f, 0.20f, 0.98f), new Color(0.68f, 0.49f, 0.12f, 0.98f), new Color(1.0f, 0.86f, 0.46f, 1.0f));
        btnPrimaryHoverTex = CreateButtonTex(new Color(0.96f, 0.76f, 0.28f, 1.0f), new Color(0.78f, 0.58f, 0.16f, 1.0f), new Color(1.0f, 0.92f, 0.62f, 1.0f));
        btnPrimaryActiveTex = CreateButtonTex(new Color(0.66f, 0.48f, 0.12f, 1.0f), new Color(0.54f, 0.38f, 0.09f, 1.0f), new Color(0.92f, 0.72f, 0.24f, 1.0f));

        topBarTex = CreateButtonTex(new Color(0.055f, 0.064f, 0.082f, 0.96f), new Color(0.036f, 0.044f, 0.058f, 0.96f), new Color(0.20f, 0.24f, 0.30f, 0.90f));
        dangerBtnTex = CreateButtonTex(new Color(0.42f, 0.11f, 0.11f, 0.96f), new Color(0.28f, 0.07f, 0.07f, 0.96f), new Color(0.86f, 0.28f, 0.24f, 0.95f));
        dangerBtnHoverTex = CreateButtonTex(new Color(0.64f, 0.16f, 0.15f, 1.0f), new Color(0.44f, 0.10f, 0.10f, 1.0f), new Color(1.0f, 0.42f, 0.36f, 1.0f));

        cardGradTex = new Texture2D(1, 64, TextureFormat.RGBA32, false);
        cardGradTex.wrapMode = TextureWrapMode.Clamp;
        Color32[] cgCols = new Color32[64];
        for (int i = 0; i < 64; i++)
        {
            float t = i / 63f; // 0 = past, 1 = tepa
            float a = Mathf.Lerp(0.92f, 0.12f, Mathf.Pow(t, 0.75f));
            cgCols[i] = new Color(0.03f, 0.04f, 0.06f, a);
        }
        cardGradTex.SetPixels32(cgCols);
        cardGradTex.Apply();
    }

    private static Texture2D CreateBorderedBoxTex(int w, int h, Color fill, Color border, Color topHighlight)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] cols = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool isEdge = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                Color c = isEdge ? border : (y == h - 2 ? topHighlight : fill);
                cols[y * w + x] = c;
            }
        }
        tex.SetPixels32(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateButtonTex(Color topCol, Color bottomCol, Color borderCol)
    {
        const int w = 8;
        const int h = 24;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] cols = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1);
            Color grad = Color.Lerp(bottomCol, topCol, t);
            for (int x = 0; x < w; x++)
            {
                bool isBorder = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                cols[y * w + x] = isBorder ? borderCol : grad;
            }
        }
        tex.SetPixels32(cols);
        tex.Apply();
        return tex;
    }

    private void EnsureStyles()
    {
        if (titleStyle != null) return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 21,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        titleStyle.normal.textColor = new Color(0.96f, 0.78f, 0.30f);

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        labelStyle.normal.textColor = new Color(0.92f, 0.94f, 0.96f);

        smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter
        };
        smallStyle.normal.textColor = new Color(0.80f, 0.85f, 0.91f);

        leftSmallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true
        };
        leftSmallStyle.normal.textColor = new Color(0.84f, 0.88f, 0.93f);

        sectionStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        sectionStyle.normal.textColor = new Color(0.96f, 0.78f, 0.30f);

        badgeStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        badgeStyle.normal.textColor = new Color(0.68f, 0.74f, 0.82f);

        metaStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        metaStyle.normal.textColor = new Color(0.32f, 0.90f, 0.50f);

        primaryBtnStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(2, 2, 2, 2)
        };
        primaryBtnStyle.normal.background = btnPrimaryNormalTex;
        primaryBtnStyle.hover.background = btnPrimaryHoverTex;
        primaryBtnStyle.active.background = btnPrimaryActiveTex;
        primaryBtnStyle.normal.textColor = new Color(0.06f, 0.06f, 0.08f);
        primaryBtnStyle.hover.textColor = Color.black;
        primaryBtnStyle.active.textColor = Color.black;

        secondaryBtnStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(2, 2, 2, 2)
        };
        secondaryBtnStyle.normal.background = btnNormalTex;
        secondaryBtnStyle.hover.background = btnHoverTex;
        secondaryBtnStyle.active.background = btnActiveTex;
        secondaryBtnStyle.normal.textColor = new Color(0.90f, 0.93f, 0.96f);
        secondaryBtnStyle.hover.textColor = Color.white;
        secondaryBtnStyle.active.textColor = Color.white;

        selectedBtnStyle = new GUIStyle(secondaryBtnStyle);
        selectedBtnStyle.normal.background = btnPrimaryNormalTex;
        selectedBtnStyle.hover.background = btnPrimaryHoverTex;
        selectedBtnStyle.active.background = btnPrimaryActiveTex;
        selectedBtnStyle.normal.textColor = new Color(0.06f, 0.06f, 0.08f);
        selectedBtnStyle.hover.textColor = Color.black;
        selectedBtnStyle.active.textColor = Color.black;

        inputStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 8, 2, 2),
            border = new RectOffset(2, 2, 2, 2)
        };
        inputStyle.normal.background = inputTex;
        inputStyle.focused.background = inputTex;
        inputStyle.hover.background = inputTex;
        inputStyle.normal.textColor = Color.white;
        inputStyle.focused.textColor = new Color(1.0f, 0.88f, 0.50f);

        bannerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        bannerStyle.normal.textColor = new Color(1.0f, 0.82f, 0.25f);

        feedStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };
        feedStyle.normal.textColor = Color.white;

        heroTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Overflow
        };
        heroTitleStyle.normal.textColor = new Color(0.98f, 0.80f, 0.30f);

        cardTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false
        };
        cardTitleStyle.normal.textColor = Color.white;

        cardDescStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true
        };
        cardDescStyle.normal.textColor = new Color(0.84f, 0.88f, 0.93f);

        arrowStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        arrowStyle.normal.textColor = new Color(0.96f, 0.76f, 0.26f, 0.95f);

        dangerBtnStyle = new GUIStyle(secondaryBtnStyle);
        dangerBtnStyle.normal.background = dangerBtnTex;
        dangerBtnStyle.hover.background = dangerBtnHoverTex;
        dangerBtnStyle.active.background = dangerBtnTex;
        dangerBtnStyle.normal.textColor = new Color(1.0f, 0.90f, 0.88f);
        dangerBtnStyle.hover.textColor = Color.white;

        cardStepSelectedStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        cardStepSelectedStyle.normal.textColor = new Color(0.05f, 0.05f, 0.07f);

        cardStepIdleStyle = new GUIStyle(cardStepSelectedStyle);
        cardStepIdleStyle.normal.textColor = new Color(0.95f, 0.80f, 0.35f);

        cardTagStyle = new GUIStyle(cardStepSelectedStyle)
        {
            fontSize = 10
        };
        cardTagStyle.normal.textColor = Color.white;

        posterTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Overflow
        };
        posterTitleStyle.normal.textColor = Color.white;

        posterShadowStyle = new GUIStyle(posterTitleStyle);
        posterShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

        posterSubStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false
        };
        posterSubStyle.normal.textColor = new Color(0.96f, 0.78f, 0.28f);

        posterPlayPillStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        posterPlayPillStyle.normal.textColor = new Color(0.05f, 0.05f, 0.07f);
    }

    void OnGUI()
    {
        if (solidTex == null || matchManager == null) return;
        Keyboard kb = Keyboard.current;
        bool interactiveOverlay = matchManager.Mode == MatchMode.Lobby || matchManager.IsPaused || matchManager.IsMatchOver;
        if (!interactiveOverlay && Event.current.type != EventType.Repaint) return;

        EnsureStyles();

        if (matchManager.Mode == MatchMode.Lobby)
        {
            DrawLobbyMenu();
            return;
        }

        DrawDamageFlash();
        DrawFlashBlindOverlay();
        DrawStimFlash();
        DrawDamageDirectionIndicator();
        DrawGrenadeWarning();
        DrawHitmarker();
        DrawMinimalVitalsStrip();
        if (matchManager.Mode == MatchMode.Host || matchManager.Mode == MatchMode.Client)
        {
            DrawMatchHeader();
        }

        if (matchManager.IsMatchOver)
        {
            DrawMatchOverSummary();
        }
        else if (matchManager.IsPaused)
        {
            DrawPauseMenu();
        }
        else if (kb != null && kb.tabKey.isPressed)
        {
            DrawTacticalTabDrawer();
        }
    }

    private void DrawLobbyMenu()
    {
        float sw = Screen.width;
        float sh = Screen.height;

        // 1. To'liq ekranli fon (tanlangan/kursor ustidagi bosqichning HD rasmi):
        Texture2D bgArt = (stageArtTex != null && selectedStageIndex >= 0 && selectedStageIndex < stageArtTex.Length)
            ? stageArtTex[selectedStageIndex]
            : null;
        if (bgArt != null)
        {
            GUI.color = new Color(0.40f, 0.42f, 0.46f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), bgArt, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(0.025f, 0.032f, 0.045f, bgArt != null ? 0.62f : 0.85f);
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), solidTex);
        GUI.color = Color.white;

        // 2. Ixcham, toza yuqori navigatsiya paneli (kesilmasdan va ortiqcha yozuvsiz):
        const float topH = 58f;
        GUI.DrawTexture(new Rect(0f, 0f, sw, topH), topBarTex != null ? topBarTex : solidTex);
        GUI.color = new Color(0.96f, 0.76f, 0.24f, 0.96f);
        GUI.DrawTexture(new Rect(0f, topH - 2f, sw, 2f), solidTex);
        GUI.DrawTexture(new Rect(20f, 13f, 4f, 32f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(34f, 13f, 240f, 32f), "TAKTIK OTISHMA", heroTitleStyle);

        // Markaziy bo'limlar:
        float tabW = Mathf.Clamp((sw - 640f) / 3f, 114f, 168f);
        float tabsTotalW = tabW * 3f + 16f;
        float tabStartX = Mathf.Max(272f, (sw - tabsTotalW) * 0.5f - 20f);
        if (GUI.Button(new Rect(tabStartX, 13f, tabW, 32f), "KAMPANIYA", lobbyTab == 0 ? selectedBtnStyle : secondaryBtnStyle))
        {
            lobbyTab = 0;
        }
        if (GUI.Button(new Rect(tabStartX + tabW + 8f, 13f, tabW, 32f), "ARENA / LAN", lobbyTab == 1 ? selectedBtnStyle : secondaryBtnStyle))
        {
            lobbyTab = 1;
        }
        if (GUI.Button(new Rect(tabStartX + (tabW + 8f) * 2f, 13f, tabW, 32f), "SOZLAMALAR", lobbyTab == 2 ? selectedBtnStyle : secondaryBtnStyle))
        {
            lobbyTab = 2;
        }

        // O'ng taraf: Chaqiruv + Chiqish (ekran chetidan yetarli bo'shliq bilan, hech qachon kesilmaydi):
        float quitW = 88f;
        float callFieldW = Mathf.Clamp(sw * 0.11f, 108f, 144f);
        float quitX = sw - quitW - 24f;
        float callFieldX = quitX - callFieldW - 10f;

        GUI.SetNextControlName("CallsignInputField");
        string updatedCallsign = GUI.TextField(new Rect(callFieldX, 15f, callFieldW, 28f), playerNameInput, 16, inputStyle);
        if (!string.Equals(updatedCallsign, playerNameInput, System.StringComparison.Ordinal))
        {
            playerNameInput = updatedCallsign;
            GameSettingsAndSave.PlayerCallsign = playerNameInput;
            GameSettingsAndSave.Save();
        }
        if (GUI.Button(new Rect(quitX, 15f, quitW, 28f), "CHIQISH", dangerBtnStyle))
        {
            QuitGameFromMenu();
            return;
        }

        // 3. Butun ekranni to'liq qoplovchi asosiy kontent:
        float pad = 18f;
        Rect fullArea = new Rect(pad, topH + 14f, sw - pad * 2f, Mathf.Max(320f, sh - topH - 28f));

        if (lobbyTab == 2)
        {
            float setW = Mathf.Min(720f, fullArea.width);
            float setH = Mathf.Min(404f, fullArea.height);
            float setX = (sw - setW) * 0.5f;
            float setY = fullArea.y + Mathf.Max(0f, (fullArea.height - setH) * 0.35f);
            DrawSettingsPanel(new Rect(setX, setY, setW, setH));
            return;
        }

        if (lobbyTab == 1)
        {
            float mpW = Mathf.Min(1220f, fullArea.width);
            float mpH = Mathf.Min(500f, fullArea.height);
            DrawMultiplayerArenaTab(new Rect((sw - mpW) * 0.5f, fullArea.y + Mathf.Max(0f, (fullArea.height - mpH) * 0.25f), mpW, mpH));
            return;
        }

        DrawCampaignSequenceTab(fullArea);
    }

    private void DrawCampaignSequenceTab(Rect area)
    {
        // Pastki toza boshlash paneli (72px) — tepasida esa BUTUN EKRANNI QOPLOVCHI 3 ta HD bosqich posteri!
        const float bottomBarH = 72f;
        const float gapBetweenBar = 14f;
        float postersH = Mathf.Max(220f, area.height - bottomBarH - gapBetweenBar);
        float posterGap = 16f;
        float posterW = (area.width - posterGap * 2f) / 3f;

        string[] stageNums = { "01", "02", "03" };
        string[] stageTitles = { "ARENA", "METRO", "SHAHAR" };
        string[] stageSubs = { "1-BOSQICH  •  3 XONA", "2-BOSQICH  •  TUNNEL", "3-BOSQICH  •  VERTOLYOT" };

        Vector2 mousePos = Event.current != null ? Event.current.mousePosition : new Vector2(-999f, -999f);
        float nowT = Time.realtimeSinceStartup;
        float uiDt = lobbyLastGuiTime > 0f ? Mathf.Clamp(nowT - lobbyLastGuiTime, 0.001f, 0.05f) : 0.016f;
        if (Event.current != null && Event.current.type == EventType.Repaint) lobbyLastGuiTime = nowT;

        // Klaviatura tezkor boshqaruvi (matn kiritish maydoni faol bo'lmaganda):
        Keyboard kb = Keyboard.current;
        if (kb != null && Event.current != null && Event.current.type == EventType.Repaint &&
            !string.Equals(GUI.GetNameOfFocusedControl(), "CallsignInputField", System.StringComparison.Ordinal))
        {
            if (kb.digit1Key.wasPressedThisFrame) { matchManager.StartSolo(playerNameInput); return; }
            if (kb.digit2Key.wasPressedThisFrame) { matchManager.StartCampaign(playerNameInput); return; }
            if (kb.digit3Key.wasPressedThisFrame) { matchManager.StartOpenCity(playerNameInput); return; }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                matchManager.StartFullCampaign(playerNameInput);
                return;
            }
        }

        for (int i = 0; i < 3; i++)
        {
            float px = area.x + i * (posterW + posterGap);
            Rect baseRect = new Rect(px, area.y, posterW, postersH);
            bool hovered = baseRect.Contains(mousePos);
            if (hovered)
            {
                selectedStageIndex = i;
            }
            bool isHighlight = hovered || selectedStageIndex == i;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                cardHoverT[i] = Mathf.MoveTowards(cardHoverT[i], hovered ? 1f : (isHighlight ? 0.35f : 0f), uiDt * 7.5f);
            }
            float ht = cardHoverT[i];

            // Kursor ustida turganda poster silliq ko'tarilib kengayadi (AAA effekt):
            float lift = ht * 4f;
            Rect drawRect = new Rect(baseRect.x - lift, baseRect.y - lift, baseRect.width + lift * 2f, baseRect.height + lift * 2f);

            // 100% poster ichini to'liq qoplovchi HD rasm (bo'sh qora qutilarsiz!):
            Texture2D art = (stageArtTex != null && i < stageArtTex.Length) ? stageArtTex[i] : null;
            if (art != null)
            {
                float lum = Mathf.Lerp(0.72f, 1.0f, ht);
                GUI.color = new Color(lum, Mathf.Lerp(0.75f, 1.0f, ht), Mathf.Lerp(0.80f, 1.0f, ht), 1f);
                GUI.DrawTexture(drawRect, art, ScaleMode.ScaleAndCrop);
            }
            else
            {
                GUI.color = new Color(0.08f, 0.10f, 0.14f, 1f);
                GUI.DrawTexture(drawRect, solidTex);
            }

            // Faqat pastki qismida silliq qoraytirish (sarlavha tiniq o'qilishi uchun):
            if (cardGradTex != null)
            {
                float gradH = drawRect.height * 0.46f;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.92f, 0.78f, ht));
                GUI.DrawTexture(new Rect(drawRect.x, drawRect.yMax - gradH, drawRect.width, gradH), cardGradTex);
            }
            GUI.color = Color.white;

            // Ramka va yuqori oltin chiziq:
            float bThick = ht > 0.6f ? 3f : (isHighlight ? 2f : 1f);
            GUI.color = Color.Lerp(
                new Color(0.32f, 0.38f, 0.46f, 0.65f),
                new Color(1.0f, 0.82f, 0.28f, 1.0f),
                ht);
            GUI.DrawTexture(new Rect(drawRect.x, drawRect.y, drawRect.width, bThick), solidTex);
            GUI.DrawTexture(new Rect(drawRect.x, drawRect.yMax - bThick, drawRect.width, bThick), solidTex);
            GUI.DrawTexture(new Rect(drawRect.x, drawRect.y, bThick, drawRect.height), solidTex);
            GUI.DrawTexture(new Rect(drawRect.xMax - bThick, drawRect.y, bThick, drawRect.height), solidTex);
            GUI.color = Color.white;

            // Yuqori-chap minimal bosqich raqami (01 / 02 / 03):
            Rect numBadge = new Rect(drawRect.x + 14f, drawRect.y + 14f, 46f, 26f);
            GUI.color = Color.Lerp(new Color(0.06f, 0.08f, 0.11f, 0.88f), new Color(0.98f, 0.78f, 0.24f, 0.98f), isHighlight ? 1f : 0f);
            GUI.DrawTexture(numBadge, solidTex);
            GUI.color = Color.white;
            GUI.Label(numBadge, stageNums[i], isHighlight ? cardStepSelectedStyle : cardStepIdleStyle);

            // Pastki-chap katta kinematografik sarlavha (ARENA / METRO / SHAHAR):
            float titleY = drawRect.yMax - 56f;
            GUI.Label(new Rect(drawRect.x + 18f, titleY - 19f, drawRect.width - 135f, 18f), stageSubs[i], posterSubStyle);
            GUI.Label(new Rect(drawRect.x + 19f, titleY + 2f, drawRect.width - 130f, 38f), stageTitles[i], posterShadowStyle);
            GUI.Label(new Rect(drawRect.x + 17f, titleY, drawRect.width - 130f, 38f), stageTitles[i], posterTitleStyle);

            // Pastki-o'ng: bir bosishda kirish tugma belgisi (▶ KIRISH):
            Rect pillRect = new Rect(drawRect.xMax - 114f, drawRect.yMax - 46f, 98f, 30f);
            GUI.color = Color.Lerp(new Color(0.10f, 0.13f, 0.18f, 0.88f), new Color(1.0f, 0.82f, 0.28f, 1f), ht);
            GUI.DrawTexture(pillRect, solidTex);
            if (ht < 0.55f)
            {
                GUI.color = new Color(0.95f, 0.75f, 0.24f, 0.78f);
                GUI.DrawTexture(new Rect(pillRect.x, pillRect.y, pillRect.width, 1f), solidTex);
                GUI.DrawTexture(new Rect(pillRect.x, pillRect.yMax - 1f, pillRect.width, 1f), solidTex);
                GUI.DrawTexture(new Rect(pillRect.x, pillRect.y, 1f, pillRect.height), solidTex);
                GUI.DrawTexture(new Rect(pillRect.xMax - 1f, pillRect.y, 1f, pillRect.height), solidTex);
            }
            GUI.color = Color.white;
            GUI.Label(pillRect, "▶ KIRISH", ht >= 0.55f ? posterPlayPillStyle : cardStepIdleStyle);

            // BITTA BOSISHDA DARHOL O'YINGA KIRISH:
            if (GUI.Button(baseRect, GUIContent.none, GUIStyle.none))
            {
                if (i == 0) matchManager.StartSolo(playerNameInput);
                else if (i == 1) matchManager.StartCampaign(playerNameInput);
                else matchManager.StartOpenCity(playerNameInput);
                return;
            }
        }

        // Posterlar orasidagi yorqin ketma-ketlik o'qlari (1 -> 2 -> 3):
        for (int i = 0; i < 2; i++)
        {
            float arrowCenterX = area.x + (i + 1) * posterW + i * posterGap + posterGap * 0.5f;
            float arrowCenterY = area.y + postersH * 0.46f;
            Rect badgeR = new Rect(arrowCenterX - 18f, arrowCenterY - 18f, 36f, 36f);
            GUI.color = new Color(0.05f, 0.06f, 0.09f, 0.92f);
            GUI.DrawTexture(badgeR, solidTex);
            GUI.color = new Color(0.98f, 0.78f, 0.26f, 0.95f);
            GUI.DrawTexture(new Rect(badgeR.x, badgeR.y, badgeR.width, 2f), solidTex);
            GUI.DrawTexture(new Rect(badgeR.x, badgeR.yMax - 2f, badgeR.width, 2f), solidTex);
            GUI.color = Color.white;
            GUI.Label(badgeR, "➔", arrowStyle);
        }

        // Pastki to'liq kenglikdagi ketma-ket boshlash paneli (ortiqcha matnsiz!):
        float barY = area.y + postersH + gapBetweenBar;
        Rect barRect = new Rect(area.x, barY, area.width, bottomBarH);
        GUI.DrawTexture(barRect, topBarTex != null ? topBarTex : solidTex);
        GUI.color = new Color(0.96f, 0.76f, 0.24f, 0.92f);
        GUI.DrawTexture(new Rect(barRect.x, barRect.y, barRect.width, 2f), solidTex);
        GUI.color = Color.white;

        if (barRect.width >= 820f)
        {
            if (GameSettingsAndSave.TotalKills > 0)
            {
                GUI.Label(new Rect(barRect.x + 18f, barRect.y + 24f, 250f, 24f),
                    $"KARYERA: {GameSettingsAndSave.TotalKills} DUSHMAN  •  {GameSettingsAndSave.TotalHeadshots} HS", badgeStyle);
            }
            GUI.Label(new Rect(barRect.xMax - 260f, barRect.y + 24f, 244f, 24f),
                "[1 / 2 / 3] BOSQICH  •  [ENTER] START", smallStyle);
        }

        float ctaW = Mathf.Clamp(barRect.width * 0.36f, 310f, 440f);
        float ctaH = 48f;
        Rect ctaRect = new Rect(barRect.x + (barRect.width - ctaW) * 0.5f, barRect.y + (barRect.height - ctaH) * 0.5f, ctaW, ctaH);
        float ctaGlow = 0.45f + 0.35f * Mathf.Sin(Time.realtimeSinceStartup * 3.4f);
        GUI.color = new Color(1.0f, 0.82f, 0.28f, ctaGlow);
        GUI.DrawTexture(new Rect(ctaRect.x - 2f, ctaRect.y - 2f, ctaRect.width + 4f, ctaRect.height + 4f), solidTex);
        GUI.color = Color.white;
        if (GUI.Button(ctaRect, "▶  BOSHLASH  (1 → 2 → 3)", primaryBtnStyle))
        {
            matchManager.StartFullCampaign(playerNameInput);
            return;
        }
    }

    private void DrawMultiplayerArenaTab(Rect area)
    {
        float colW1 = (area.width - 20f) * 0.48f;
        float colX1 = area.x;
        float colX2 = colX1 + colW1 + 20f;
        float colW2 = area.width - 20f - colW1;

        // Chap ustun: Arena va Jamoaviy rejim sozlamalari
        GUI.DrawTexture(new Rect(colX1, area.y, colW1, area.height), panelTex != null ? panelTex : solidTex);
        GUI.color = new Color(0.95f, 0.75f, 0.24f, 0.95f);
        GUI.DrawTexture(new Rect(colX1, area.y, colW1, 3f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(colX1 + 18f, area.y + 16f, colW1 - 36f, 24f), "ARENA VA JAMOAVIY JANG (4v4 / FFA)", sectionStyle);
        GUI.Label(new Rect(colX1 + 18f, area.y + 42f, colW1 - 36f, 36f),
            "AI botlar bilan tezkor mashq qiling yoki mahalliy Wi-Fi / LAN tarmoqda do'stlaringiz bilan jamoaviy xona oching.",
            leftSmallStyle);

        GUI.Label(new Rect(colX1 + 18f, area.y + 92f, 92f, 28f), "AI Botlar:", labelStyle);
        float botBtnW = (colW1 - 128f) / 3f;
        DrawBotCountButton(new Rect(colX1 + 110f, area.y + 92f, botBtnW - 6f, 28f), 6);
        DrawBotCountButton(new Rect(colX1 + 110f + botBtnW, area.y + 92f, botBtnW - 6f, 28f), 10);
        DrawBotCountButton(new Rect(colX1 + 110f + botBtnW * 2f, area.y + 92f, botBtnW - 2f, 28f), 12);

        GUI.Label(new Rect(colX1 + 18f, area.y + 134f, colW1 - 36f, 22f), "Jang rejimi:", labelStyle);
        float modeW = (colW1 - 44f) * 0.5f;
        if (GUI.Button(new Rect(colX1 + 18f, area.y + 160f, modeW, 34f), "JAMOAVIY (4v4)", matchManager.TeamDeathmatchEnabled ? selectedBtnStyle : secondaryBtnStyle))
        {
            matchManager.TeamDeathmatchEnabled = true;
        }
        if (GUI.Button(new Rect(colX1 + 26f + modeW, area.y + 160f, modeW, 34f), "YAKKA (FFA)", !matchManager.TeamDeathmatchEnabled ? selectedBtnStyle : secondaryBtnStyle))
        {
            matchManager.TeamDeathmatchEnabled = false;
        }

        if (GUI.Button(new Rect(colX1 + 18f, area.y + 214f, colW1 - 36f, 44f),
            matchManager.TeamDeathmatchEnabled ? "▶  JAMOAVIY XONA OCHISH (HOST)" : "▶  XONA OCHISH (HOST)", primaryBtnStyle))
        {
            matchManager.HostMatch(playerNameInput);
            return;
        }

        if (GUI.Button(new Rect(colX1 + 18f, area.y + 270f, colW1 - 36f, 38f), "ARENA: SOLO MASHQ (BOTLAR BILAN)", secondaryBtnStyle))
        {
            matchManager.StartSolo(playerNameInput);
            return;
        }

        GUI.Label(new Rect(colX1 + 18f, area.y + area.height - 40f, colW1 - 36f, 24f),
            $"Sizning lokal IP manzilingiz: {cachedHostIps}", badgeStyle);

        // O'ng ustun: LAN xonalar va IP orqali ulanish
        GUI.DrawTexture(new Rect(colX2, area.y, colW2, area.height), panelTex != null ? panelTex : solidTex);
        GUI.color = new Color(0.32f, 0.56f, 0.86f, 0.92f);
        GUI.DrawTexture(new Rect(colX2, area.y, colW2, 3f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(colX2 + 18f, area.y + 16f, colW2 - 36f, 24f), "WI-FI / LAN TARMOQ XONALARI", sectionStyle);

        GUI.Label(new Rect(colX2 + 18f, area.y + 54f, 34f, 30f), "IP:", labelStyle);
        joinIpInput = GUI.TextField(new Rect(colX2 + 54f, area.y + 54f, colW2 - 178f, 30f), joinIpInput, 32, inputStyle);
        if (GUI.Button(new Rect(colX2 + colW2 - 114f, area.y + 54f, 96f, 30f), "ULANISH", primaryBtnStyle))
        {
            matchManager.JoinMatch(joinIpInput, playerNameInput);
            return;
        }

        string subInfo = (netSession != null && !string.IsNullOrEmpty(netSession.StatusText))
            ? netSession.StatusText
            : "Tarmoqdagi faol o'yin xonalari:";
        GUI.Label(new Rect(colX2 + 18f, area.y + 98f, colW2 - 36f, 22f), subInfo, leftSmallStyle);

        float lanH = Mathf.Max(140f, area.height - 144f);
        GUI.DrawTexture(new Rect(colX2 + 18f, area.y + 126f, colW2 - 36f, lanH), inputTex != null ? inputTex : solidTex);

        if (netSession == null || netSession.DiscoveredRooms.Count == 0)
        {
            GUI.Label(new Rect(colX2 + 26f, area.y + 134f, colW2 - 52f, lanH - 16f),
                "Hozircha LAN xona topilmadi.\nDo'stingiz bitta Wi-Fi tarmoqda Xona ochganda avtomatik shu yerda paydo bo'ladi.",
                smallStyle);
        }
        else
        {
            float rowY = area.y + 136f;
            int maxRows = Mathf.Min(6, netSession.DiscoveredRooms.Count);
            for (int i = 0; i < maxRows; i++)
            {
                DiscoveredLanRoom room = netSession.DiscoveredRooms[i];
                GUI.Label(new Rect(colX2 + 28f, rowY, colW2 - 134f, 28f),
                    $"{room.HostName} ({room.IpAddress}) [{room.PlayerCount}/8]", labelStyle);
                if (GUI.Button(new Rect(colX2 + colW2 - 104f, rowY, 76f, 28f), "KIRISH", secondaryBtnStyle))
                {
                    joinIpInput = room.IpAddress;
                    matchManager.JoinMatch(room.IpAddress, playerNameInput);
                    return;
                }
                rowY += 34f;
            }
        }
    }

    private static void QuitGameFromMenu()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void DrawBotCountButton(Rect rect, int count)
    {
        bool selected = matchManager.DesiredBotCount == count;
        if (GUI.Button(rect, count == 0 ? "0 Bot" : count + " Bot", selected ? selectedBtnStyle : secondaryBtnStyle))
        {
            matchManager.DesiredBotCount = count;
        }
    }

    private void DrawMatchHeader()
    {
        PlayerRecord localRec = matchManager.GetLocalRecord();
        int myKills = localRec != null ? localRec.Kills : 0;
        int leaderKills = matchManager.GetLeaderScore(out string leaderName);

        const float w = 440f;
        const float h = 44f;
        float x = (Screen.width - w) * 0.5f;
        const float y = 14f;

        GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.82f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = Color.white;

        string line;
        if (matchManager.TeamDeathmatchEnabled)
        {
            matchManager.GetTeamScores(out int blueKills, out int redKills);
            string myTeam = ArenaMatchManager.GetTeamLabel(matchManager.LocalPlayerTeam);
            line = $"KO'K (ALFA): {blueKills}   VS   QIZIL (BRAVO): {redKills}   |   Maqsad: {matchManager.winScore}   [{myTeam}]";
        }
        else
        {
            line = $"SIZ: {myKills}   |   YETAKCHI ({leaderName}): {leaderKills} / {matchManager.winScore}";
        }
        GUI.Label(new Rect(x + 8f, y + 4f, w - 16f, 20f), line, smallStyle);

        string sub = matchManager.Mode == MatchMode.Host
            ? $"HOST IP: {cachedHostIps}   |   O'yinchilar: {matchManager.Players.Count}"
            : (matchManager.Mode == MatchMode.Client
                ? $"CLIENT   |   O'yinchilar: {matchManager.Players.Count}"
                : (matchManager.IsFullCampaignSequence
                    ? $"1/3 BOSQICH: ARENA  |  G'alaba uchun {matchManager.winScore} ta bot o'ldiring!"
                    : "SOLO MASHQ"));
        GUI.Label(new Rect(x + 8f, y + 21f, w - 16f, 18f), sub, smallStyle);
    }

    private void DrawKillFeed()
    {
        if (matchManager.KillFeed.Count == 0) return;

        float y = 20f;
        for (int i = matchManager.KillFeed.Count - 1; i >= 0; i--)
        {
            KillFeedEntry entry = matchManager.KillFeed[i];
            feedStyle.normal.textColor = entry.IsHeadshot
                ? new Color(1.0f, 0.45f, 0.32f)
                : new Color(0.92f, 0.96f, 1.0f);
            GUI.Label(new Rect(Screen.width - 360f, y, 340f, 22f), entry.Text, feedStyle);
            y += 22f;
        }
    }

    private void DrawVitalsBars()
    {
        PlayerRecord localRec = matchManager.GetLocalRecord();
        float hp = localRec != null ? localRec.Health : 100f;
        float sh = localRec != null ? localRec.Shield : 50f;

        const float x = 22f;
        float y = Screen.height - 74f;
        const float barW = 220f;

        GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.78f);
        GUI.DrawTexture(new Rect(x - 6f, y - 6f, barW + 12f, 56f), solidTex);

        // Shield bar
        GUI.color = new Color(0.10f, 0.18f, 0.26f, 0.9f);
        GUI.DrawTexture(new Rect(x, y, barW, 14f), solidTex);
        GUI.color = new Color(0.20f, 0.85f, 1.0f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, barW * Mathf.Clamp01(sh / matchManager.maxShield), 14f), solidTex);

        // Health bar
        GUI.color = new Color(0.20f, 0.08f, 0.08f, 0.9f);
        GUI.DrawTexture(new Rect(x, y + 20f, barW, 20f), solidTex);
        GUI.color = hp > 35f ? new Color(0.22f, 0.88f, 0.45f, 0.95f) : new Color(0.95f, 0.25f, 0.25f, 0.95f);
        GUI.DrawTexture(new Rect(x, y + 20f, barW * Mathf.Clamp01(hp / matchManager.maxHealth), 20f), solidTex);
        GUI.color = Color.white;
    }

    private void DrawHitmarker()
    {
        if (matchManager.HitmarkerTimer <= 0f) return;

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        GUI.color = (matchManager.HitmarkerIsHeadshot || matchManager.HitmarkerIsKill)
            ? new Color(1.0f, 0.22f, 0.22f, 0.95f)
            : new Color(1f, 1f, 1f, 0.95f);

        for (int s = 4; s <= 11; s += 2)
        {
            GUI.DrawTexture(new Rect(cx - s - 1f, cy - s - 1f, 3f, 3f), solidTex);
            GUI.DrawTexture(new Rect(cx + s - 1f, cy - s - 1f, 3f, 3f), solidTex);
            GUI.DrawTexture(new Rect(cx - s - 1f, cy + s - 1f, 3f, 3f), solidTex);
            GUI.DrawTexture(new Rect(cx + s - 1f, cy + s - 1f, 3f, 3f), solidTex);
        }
        GUI.color = Color.white;
    }

    private void DrawFlashBlindOverlay()
    {
        if (matchManager.FlashBlindAlpha <= 0.01f) return;
        GUI.color = new Color(1f, 1f, 1f, matchManager.FlashBlindAlpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), solidTex);
        GUI.color = Color.white;
    }
    private void DrawDamageFlash()
    {
        if (matchManager.DamageFlashAlpha <= 0.01f) return;

        GUI.color = new Color(0.90f, 0.08f, 0.08f, matchManager.DamageFlashAlpha * 0.38f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, 28f), solidTex);
        GUI.DrawTexture(new Rect(0, Screen.height - 28f, Screen.width, 28f), solidTex);
        GUI.DrawTexture(new Rect(0, 0, 28f, Screen.height), solidTex);
        GUI.DrawTexture(new Rect(Screen.width - 28f, 0, 28f, Screen.height), solidTex);
        GUI.color = Color.white;
    }

    private void DrawCenterBanner(string text, Color color)
    {
        const float w = 440f;
        const float h = 92f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.38f;

        GUI.color = new Color(0.03f, 0.06f, 0.12f, 0.86f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = Color.white;
        bannerStyle.normal.textColor = color;
        GUI.Label(new Rect(x + 12f, y + 8f, w - 24f, h - 16f), text, bannerStyle);
    }

    private void DrawScoreboard()
    {
        const float w = 460f;
        float h = 84f + matchManager.Players.Count * 28f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        GUI.color = new Color(0.03f, 0.07f, 0.14f, 0.92f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = Color.white;

        string headerText = matchManager.TeamDeathmatchEnabled ? "JAMOAVIY HISOB JADVALI [TAB]" : "HISOB JADVALI [TAB]";
        GUI.Label(new Rect(x + 12f, y + 10f, w - 24f, 26f), headerText, titleStyle);

        float rowY = y + 46f;
        GUI.Label(new Rect(x + 20f, rowY, 240f, 22f), "O'yinchi / Jamoa", labelStyle);
        GUI.Label(new Rect(x + 275f, rowY, 70f, 22f), "Kill", labelStyle);
        GUI.Label(new Rect(x + 355f, rowY, 70f, 22f), "O'lim", labelStyle);
        rowY += 24f;

        foreach (KeyValuePair<int, PlayerRecord> kv in matchManager.Players)
        {
            PlayerRecord rec = kv.Value;
            string displayName = rec.Name;
            if (matchManager.TeamDeathmatchEnabled)
            {
                int tid = matchManager.GetPlayerTeam(kv.Key);
                displayName = (tid == 0 ? "[ALFA] " : "[BRAVO] ") + rec.Name;
                GUI.color = tid == 0 ? new Color(0.45f, 0.85f, 1.0f) : new Color(1.0f, 0.52f, 0.48f);
            }
            GUI.Label(new Rect(x + 20f, rowY, 240f, 22f), displayName, labelStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 275f, rowY, 70f, 22f), rec.Kills.ToString(), labelStyle);
            GUI.Label(new Rect(x + 355f, rowY, 70f, 22f), rec.Deaths.ToString(), labelStyle);
            rowY += 26f;
        }
    }

    private void DrawMatchOverSummary()
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.80f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), solidTex);

        const float w = 470f;
        const float h = 300f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(x, y, w, h), panelTex != null ? panelTex : solidTex);
        bool won = string.IsNullOrEmpty(matchManager.WinnerName) || matchManager.WinnerName == matchManager.LocalPlayerName;
        GUI.color = won ? new Color(0.24f, 0.92f, 0.52f, 0.96f) : new Color(0.95f, 0.30f, 0.24f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, w, 4f), solidTex);
        GUI.color = Color.white;

        string title = won ? "G'ALABA — JANG YAKUNLANDI!" : $"JANG YAKUNLANDI (G'OLIB: {matchManager.WinnerName})";
        GUI.Label(new Rect(x + 16f, y + 18f, w - 32f, 30f), title, sectionStyle);

        string rank = matchManager.GetSessionCombatRank();
        GUI.Label(new Rect(x + 22f, y + 60f, w - 44f, 24f), $"Jangovar daraja (Rank):   [ {rank} ]", sectionStyle);
        GUI.Label(new Rect(x + 22f, y + 96f, w - 44f, 24f), $"Yo'q qilingan dushmanlar:   {matchManager.SessionKills}", labelStyle);
        GUI.Label(new Rect(x + 22f, y + 124f, w - 44f, 24f), $"Headshotlar:   {matchManager.SessionHeadshots}", labelStyle);
        GUI.Label(new Rect(x + 22f, y + 152f, w - 44f, 24f), $"Otish aniqligi:   {matchManager.SessionAccuracyPercent}%  ({matchManager.SessionShotsHit}/{matchManager.SessionShotsFired})", labelStyle);
        GUI.Label(new Rect(x + 22f, y + 180f, w - 44f, 24f), $"Sarflangan vaqt:   {matchManager.FormatSessionTime()}   |   O'limlar: {matchManager.SessionDeaths}", labelStyle);

        if (GUI.Button(new Rect(x + 24f, y + h - 58f, 200f, 38f), "QAYTA O'YNASH", primaryBtnStyle))
        {
            matchManager.RestartCurrentMode();
        }
        if (GUI.Button(new Rect(x + w - 224f, y + h - 58f, 200f, 38f), "BOSH MENYUGA", secondaryBtnStyle))
        {
            matchManager.ReturnToLobby();
        }
    }

    private void DrawPauseMenu()
    {
        if (showSettingsPanel)
        {
            float sw = Mathf.Min(580f, Screen.width - 40f);
            float sh = Mathf.Min(432f, Screen.height - 32f);
            float sx = (Screen.width - sw) * 0.5f;
            float sy = (Screen.height - sh) * 0.5f;
            GUI.DrawTexture(new Rect(sx, sy, sw, sh), panelTex != null ? panelTex : solidTex);
            GUI.color = new Color(0.92f, 0.72f, 0.24f, 0.95f);
            GUI.DrawTexture(new Rect(sx, sy, sw, 3f), solidTex);
            GUI.color = Color.white;
            DrawSettingsPanel(new Rect(sx + 18f, sy + 16f, sw - 36f, sh - 74f));
            if (GUI.Button(new Rect(sx + sw * 0.5f - 85f, sy + sh - 46f, 170f, 34f), "YOPISH", primaryBtnStyle))
            {
                showSettingsPanel = false;
            }
            return;
        }

        const float w = 360f;
        const float h = 308f;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        GUI.DrawTexture(new Rect(x, y, w, h), panelTex != null ? panelTex : solidTex);
        GUI.color = new Color(0.92f, 0.72f, 0.24f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, w, 3f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x + 12f, y + 14f, w - 24f, 28f), "PAUZA", sectionStyle);
        GUI.Label(new Rect(x + 16f, y + 44f, w - 32f, 22f),
            $"O'ldirildi: {matchManager.SessionKills}  |  HS: {matchManager.SessionHeadshots}  |  Aniqlik: {matchManager.SessionAccuracyPercent}%  |  {matchManager.FormatSessionTime()}",
            badgeStyle);

        if (GUI.Button(new Rect(x + 40f, y + 78f, w - 80f, 38f), "DAVOM ETISH", primaryBtnStyle))
        {
            matchManager.TogglePause();
        }

        if (GUI.Button(new Rect(x + 40f, y + 126f, w - 80f, 36f), "QAYTA BOSHLASH", secondaryBtnStyle))
        {
            showSettingsPanel = false;
            matchManager.RestartCurrentMode();
        }

        if (GUI.Button(new Rect(x + 40f, y + 172f, w - 80f, 36f), "SOZLAMALAR", secondaryBtnStyle))
        {
            showSettingsPanel = true;
        }

        if (GUI.Button(new Rect(x + 40f, y + 218f, w - 80f, 36f), "BOSH MENYUGA CHIQISH", secondaryBtnStyle))
        {
            showSettingsPanel = false;
            matchManager.ReturnToLobby();
        }
    }

    private void DrawSettingsPanel(Rect area)
    {
        GameSettingsAndSave.EnsureLoaded();
        GUI.DrawTexture(area, subPanelTex != null ? subPanelTex : solidTex);
        GUI.Label(new Rect(area.x + 16f, area.y + 10f, area.width - 32f, 24f), "SOZLAMALAR (AVTOMATIK SAQLANADI)", sectionStyle);

        float rowY = area.y + 48f;
        bool changed = false;

        GUI.Label(new Rect(area.x + 16f, rowY, 210f, 24f), $"Sichqoncha sezgirligi: {GameSettingsAndSave.MouseSensitivity:F2}", labelStyle);
        float newSens = GUI.HorizontalSlider(new Rect(area.x + 235f, rowY + 6f, area.width - 260f, 18f), GameSettingsAndSave.MouseSensitivity, 0.04f, 0.40f);
        if (Mathf.Abs(newSens - GameSettingsAndSave.MouseSensitivity) > 0.002f)
        {
            GameSettingsAndSave.MouseSensitivity = newSens;
            changed = true;
        }
        rowY += 40f;

        GUI.Label(new Rect(area.x + 16f, rowY, 210f, 24f), $"Umumiy ovoz: {Mathf.RoundToInt(GameSettingsAndSave.MasterVolume * 100f)}%", labelStyle);
        float newMaster = GUI.HorizontalSlider(new Rect(area.x + 235f, rowY + 6f, area.width - 260f, 18f), GameSettingsAndSave.MasterVolume, 0f, 1f);
        if (Mathf.Abs(newMaster - GameSettingsAndSave.MasterVolume) > 0.01f)
        {
            GameSettingsAndSave.MasterVolume = newMaster;
            changed = true;
        }
        rowY += 40f;

        GUI.Label(new Rect(area.x + 16f, rowY, 210f, 24f), $"Musiqa ovozi: {Mathf.RoundToInt(GameSettingsAndSave.MusicVolume * 100f)}%", labelStyle);
        float newMusic = GUI.HorizontalSlider(new Rect(area.x + 235f, rowY + 6f, area.width - 260f, 18f), GameSettingsAndSave.MusicVolume, 0f, 1f);
        if (Mathf.Abs(newMusic - GameSettingsAndSave.MusicVolume) > 0.01f)
        {
            GameSettingsAndSave.MusicVolume = newMusic;
            changed = true;
        }
        rowY += 44f;

        GUI.Label(new Rect(area.x + 16f, rowY, 210f, 26f), "Grafika va FPS rejimi:", labelStyle);
        float optW = (area.width - 265f) / 3f;
        string[] gfxLabels = { "Past (Tez)", "O'rta", "Yuqori" };
        for (int g = 0; g < 3; g++)
        {
            Rect br = new Rect(area.x + 235f + g * (optW + 5f), rowY, optW, 28f);
            if (GUI.Button(br, gfxLabels[g], GameSettingsAndSave.GraphicsTier == g ? selectedBtnStyle : secondaryBtnStyle))
            {
                GameSettingsAndSave.GraphicsTier = g;
                changed = true;
            }
        }
        rowY += 42f;

        GUI.Label(new Rect(area.x + 16f, rowY, 210f, 26f), "Qiyinchilik darajasi:", labelStyle);
        string[] diffLabels = { "Oson", "O'rta", "Qiyin" };
        for (int d = 0; d < 3; d++)
        {
            Rect br = new Rect(area.x + 235f + d * (optW + 5f), rowY, optW, 28f);
            if (GUI.Button(br, diffLabels[d], GameSettingsAndSave.Difficulty == d ? selectedBtnStyle : secondaryBtnStyle))
            {
                GameSettingsAndSave.Difficulty = d;
                changed = true;
            }
        }
        rowY += 42f;

        GUI.Label(new Rect(area.x + 16f, rowY, 210f, 24f), $"Kamera burchagi (FOV): {Mathf.RoundToInt(GameSettingsAndSave.FpsFov)}°", labelStyle);
        float newFov = GUI.HorizontalSlider(new Rect(area.x + 235f, rowY + 6f, area.width - 260f, 18f), GameSettingsAndSave.FpsFov, 58f, 74f);
        if (Mathf.Abs(newFov - GameSettingsAndSave.FpsFov) > 0.25f)
        {
            GameSettingsAndSave.FpsFov = Mathf.Round(newFov);
            changed = true;
        }
        rowY += 38f;

        GUI.Label(new Rect(area.x + 16f, rowY, 210f, 26f), "FPS ko'rsatkich [F8]:", labelStyle);
        if (GUI.Button(new Rect(area.x + 235f, rowY, 150f, 26f), GameSettingsAndSave.ShowFpsCounter ? "YOQILGAN" : "O'CHIRILGAN", GameSettingsAndSave.ShowFpsCounter ? selectedBtnStyle : secondaryBtnStyle))
        {
            GameSettingsAndSave.ShowFpsCounter = !GameSettingsAndSave.ShowFpsCounter;
            changed = true;
        }

        if (changed)
        {
            GameSettingsAndSave.Save();
            GameSettingsAndSave.ApplyRuntimeSettings(matchManager != null ? matchManager.localMovement : null);
        }
    }

    private void DrawStimFlash()
    {
        if (matchManager.StimFlashAlpha <= 0.01f) return;
        GUI.color = new Color(0.18f, 0.92f, 0.42f, matchManager.StimFlashAlpha * 0.28f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, 18f), solidTex);
        GUI.DrawTexture(new Rect(0, Screen.height - 18f, Screen.width, 18f), solidTex);
        GUI.DrawTexture(new Rect(0, 0, 18f, Screen.height), solidTex);
        GUI.DrawTexture(new Rect(Screen.width - 18f, 0, 18f, Screen.height), solidTex);
        GUI.color = Color.white;
    }

    private void DrawDamageDirectionIndicator()
    {
        if (matchManager.DamageIndicatorTimer <= 0f || !matchManager.HasDamageSource || matchManager.localMovement == null) return;
        Transform tr = matchManager.localMovement.transform;
        Vector3 toSrc = matchManager.LastDamageSourcePos - tr.position;
        toSrc.y = 0f;
        if (toSrc.sqrMagnitude < 0.04f) return;
        toSrc.Normalize();

        Vector3 fwd = tr.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = tr.right; right.y = 0f; right.Normalize();
        float xDir = Vector3.Dot(toSrc, right);
        float zDir = Vector3.Dot(toSrc, fwd);
        float angle = Mathf.Atan2(xDir, zDir);

        float alpha = Mathf.Clamp01(matchManager.DamageIndicatorTimer / 1.35f) * 0.85f;
        float cx = Screen.width * 0.5f + Mathf.Sin(angle) * 96f;
        float cy = Screen.height * 0.5f - Mathf.Cos(angle) * 96f;

        Matrix4x4 prevMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle * Mathf.Rad2Deg, new Vector2(cx, cy));
        GUI.color = new Color(1.0f, 0.16f, 0.14f, alpha);
        GUI.DrawTexture(new Rect(cx - 14f, cy - 5f, 28f, 10f), solidTex);
        GUI.matrix = prevMatrix;
        GUI.color = Color.white;
    }

    private void DrawGrenadeWarning()
    {
        if (matchManager.localMovement == null || matchManager.IsLocalDead || matchManager.IsPaused) return;
        if (!EnemyFragGrenade.TryGetNearestDanger(matchManager.localMovement.transform.position, 7.5f, out _, out float dist)) return;

        const float w = 150f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.5f - 90f;
        GUI.color = new Color(0.28f, 0.04f, 0.04f, 0.86f);
        GUI.DrawTexture(new Rect(x, y, w, 26f), solidTex);
        GUI.color = Color.white;
        int distDec = Mathf.RoundToInt(dist * 10f);
        if (distDec != cachedGrenadeDistDec)
        {
            cachedGrenadeDistDec = distDec;
            cachedGrenadeWarnText = "▲ GRANATA (" + (distDec / 10f).ToString("F1") + "m)";
        }
        GUI.Label(new Rect(x, y, w, 26f), cachedGrenadeWarnText, labelStyle);
    }

    private void DrawMinimalVitalsStrip()
    {
        if (matchManager.IsOverlayOpen ||
            FlyableHelicopterController.ActiveFlyingInstance != null ||
            EscapeCarController.ActiveDrivingInstance != null)
        {
            return;
        }
        PlayerRecord rec = matchManager.GetLocalRecord();
        if (rec == null) return;

        const float x = 18f;
        float y = Screen.height - 32f;
        const float barW = 148f;

        GUI.color = new Color(0.04f, 0.06f, 0.08f, 0.72f);
        GUI.DrawTexture(new Rect(x - 4f, y - 4f, barW + 8f, 22f), solidTex);

        // Shield (ingichka chiziq):
        GUI.color = new Color(0.24f, 0.82f, 1.0f, 0.90f);
        GUI.DrawTexture(new Rect(x, y, barW * Mathf.Clamp01(rec.Shield / Mathf.Max(1f, matchManager.maxShield)), 4f), solidTex);

        // Jon (ingichka chiziq):
        GUI.color = rec.Health > 35f ? new Color(0.26f, 0.88f, 0.45f, 0.92f) : new Color(0.95f, 0.25f, 0.22f, 0.95f);
        GUI.DrawTexture(new Rect(x, y + 7f, barW * Mathf.Clamp01(rec.Health / Mathf.Max(1f, matchManager.maxHealth)), 7f), solidTex);

        // Dori [Q] belgisi:
        GUI.color = Color.white;
        if (matchManager.StimpacksLeft != cachedStimN)
        {
            cachedStimN = matchManager.StimpacksLeft;
            cachedStimText = "[Q] x" + cachedStimN;
        }
        GUI.Label(new Rect(x + barW + 10f, y - 5f, 92f, 24f), cachedStimText, labelStyle);
    }

    private void DrawTacticalTabDrawer()
    {
        if (matchManager.Mode == MatchMode.Host || matchManager.Mode == MatchMode.Client)
        {
            DrawScoreboard();
            return;
        }

        const float w = 560f;
        const float h = 118f;
        float x = (Screen.width - w) * 0.5f;
        float y = 52f;
        GUI.color = new Color(0.05f, 0.08f, 0.11f, 0.92f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.92f, 0.72f, 0.24f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, w, 2.5f), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x + 14f, y + 8f, w - 28f, 22f), "TAKTIK VAZIFA VA STATISTIKA [TAB]", sectionStyle);
        GUI.Label(new Rect(x + 14f, y + 32f, w - 28f, 22f), matchManager.GetActiveObjectiveSummary(), labelStyle);
        GUI.Label(new Rect(x + 14f, y + 58f, w - 28f, 22f),
            $"O'ldirilganlar: {matchManager.SessionKills}  |  Headshot: {matchManager.SessionHeadshots}  |  Aniqlik: {matchManager.SessionAccuracyPercent}%  |  Vaqt: {matchManager.FormatSessionTime()}  |  Rank: {matchManager.GetSessionCombatRank()}",
            labelStyle);
        GUI.Label(new Rect(x + 14f, y + 84f, w - 28f, 22f), "WASD: Yurish | E: Ochish/Olish | G: Granata | Q: Dori | F: Fonar/Stealth | R: O'qlash | ESC: Pauza", badgeStyle);
    }
}
