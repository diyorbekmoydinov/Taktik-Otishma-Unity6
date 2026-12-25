using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// [F8] FPS hisoblagich (Zero-GC): joriy FPS, o'rtacha va eng past 1% ko'rsatkich.
/// Matn soniyasiga 2 marta yangilanadi; o'chiq holatda xarajat ~0.
/// </summary>
public class FpsCounterHud : MonoBehaviour
{
    private static FpsCounterHud instance;
    private bool visible;
    private float accumTime;
    private int accumFrames;
    private float worstFrameMs;
    private float curFps;
    private float avgFps;
    private float lowMs;
    private string hudText = string.Empty;
    private float nextTextRefresh;
    private static Texture2D solidTex;
    private static GUIStyle hudStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        solidTex = null;
        hudStyle = null;
    }

    public static void SetVisible(bool show)
    {
        if (instance != null) instance.visible = show;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<FpsCounterHud>() != null) return;
        GameObject go = new GameObject("FpsCounterHud");
        go.AddComponent<FpsCounterHud>();
    }

    void Awake()
    {
        instance = this;
        GameSettingsAndSave.EnsureLoaded();
        visible = GameSettingsAndSave.ShowFpsCounter;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
        {
            visible = !visible;
            GameSettingsAndSave.ShowFpsCounter = visible;
            GameSettingsAndSave.Save();
        }
        if (!visible) return;

        float ms = Time.unscaledDeltaTime * 1000f;
        accumTime += Time.unscaledDeltaTime;
        accumFrames++;
        if (ms > worstFrameMs) worstFrameMs = ms;

        if (accumTime >= 0.5f)
        {
            avgFps = accumFrames / accumTime;
            curFps = 1000f / Mathf.Max(0.01f, ms);
            lowMs = worstFrameMs;
            accumTime = 0f;
            accumFrames = 0;
            worstFrameMs = 0f;
        }
    }

    void OnGUI()
    {
        if (!visible || Event.current.type != EventType.Repaint) return;
        if (StageLoadingOverlay.IsLoading) return;
        if (ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.Mode == MatchMode.Lobby) return;

        if (solidTex == null)
        {
            solidTex = new Texture2D(1, 1);
            solidTex.SetPixel(0, 0, Color.white);
            solidTex.Apply();
        }
        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
        }

        if (Time.unscaledTime >= nextTextRefresh)
        {
            nextTextRefresh = Time.unscaledTime + 0.5f;
            hudText = "FPS: " + Mathf.RoundToInt(curFps) + "  (ort: " + Mathf.RoundToInt(avgFps) + " | min: " + lowMs.ToString("F0") + " ms)";
        }

        const float w = 210f;
        const float h = 26f;
        GUI.color = new Color(0.02f, 0.04f, 0.08f, 0.85f);
        GUI.DrawTexture(new Rect(10f, 10f, w, h), solidTex);
        hudStyle.normal.textColor = curFps >= 55f ? new Color(0.3f, 0.95f, 0.45f) : (curFps >= 30f ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.35f, 0.3f));
        GUI.color = Color.white;
        GUI.Label(new Rect(16f, 10f, w, h), hudText, hudStyle);
    }
}
