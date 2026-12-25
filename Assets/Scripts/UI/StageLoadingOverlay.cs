using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Fullscreen HUD loading screen showing the target zone's photorealistic artwork,
/// progress bar, and smooth fade-out when switching zones so the screen never appears frozen.
/// </summary>
public class StageLoadingOverlay : MonoBehaviour
{
    private static StageLoadingOverlay instance;

    private bool isActive;
    private Texture2D backgroundTex;
    private Texture2D whiteTex;
    private float progress;
    private float overlayAlpha;
    private Coroutine activeCoroutine;
    private AudioSource transitionAudio;
    private int transitionSoundIndex;

    public static bool IsLoading => instance != null && instance.isActive;

    private static StageLoadingOverlay EnsureInstance()
    {
        if (instance != null) return instance;

        GameObject go = new GameObject("StageLoadingOverlay");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<StageLoadingOverlay>();
        return instance;
    }

    public static void RunTransition(
        string imageResourceName,
        string title,
        string subtitle,
        string tip,
        Action buildAction,
        Action onFinished = null)
    {
        StageLoadingOverlay runner = EnsureInstance();
        runner.BeginTransition(imageResourceName, title, subtitle, tip, buildAction, onFinished);
    }

    private void BeginTransition(
        string imageResourceName,
        string title,
        string subtitle,
        string tip,
        Action buildAction,
        Action onFinished)
    {
        if (activeCoroutine != null)
        {
            StopCoroutine(activeCoroutine);
            activeCoroutine = null;
        }

        if (transitionAudio == null)
        {
            transitionAudio = gameObject.AddComponent<AudioSource>();
            transitionAudio.playOnAwake = false;
            transitionAudio.spatialBlend = 0f;
            transitionAudio.ignoreListenerPause = true;
        }

        progress = 0.08f;
        overlayAlpha = 1f;
        isActive = true;

        backgroundTex = string.IsNullOrEmpty(imageResourceName)
            ? null
            : Resources.Load<Texture2D>("LoadingScreens/" + imageResourceName);

        activeCoroutine = StartCoroutine(TransitionRoutine(buildAction, onFinished));
    }

    private IEnumerator TransitionRoutine(Action buildAction, Action onFinished)
    {
        // Let at least 2 rendered frames display the full-screen loading artwork before heavy scene setup.
        yield return null;
        progress = 0.22f;
        yield return null;

        if (buildAction != null)
        {
            buildAction();
        }

        progress = 0.74f;
        yield return null;

        float rampElapsed = 0f;
        const float rampDuration = 0.42f;
        while (rampElapsed < rampDuration)
        {
            rampElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(rampElapsed / rampDuration);
            progress = Mathf.Lerp(0.74f, 1.0f, t);
            yield return null;
        }

        progress = 1.0f;

        // Yangi bosqich ochilayotganda haqiqiy kinematografik zona ovozi:
        if (transitionAudio != null)
        {
            AudioClip sting = TacticalAudioBank.GetZoneTransitionStingerClip(transitionSoundIndex++);
            if (sting != null)
            {
                transitionAudio.pitch = 1.0f;
                transitionAudio.PlayOneShot(sting, 0.92f);
            }
        }

        float fadeElapsed = 0f;
        const float fadeDuration = 0.30f;
        while (fadeElapsed < fadeDuration)
        {
            fadeElapsed += Time.unscaledDeltaTime;
            overlayAlpha = 1f - Mathf.Clamp01(fadeElapsed / fadeDuration);
            yield return null;
        }

        overlayAlpha = 0f;
        isActive = false;
        activeCoroutine = null;
        onFinished?.Invoke();
    }

    private void EnsureTexturesAndStyles()
    {
        if (whiteTex == null)
        {
            whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
        }
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !isActive || overlayAlpha <= 0.005f) return;

        EnsureTexturesAndStyles();
        GUI.depth = -100;

        float sw = Screen.width;
        float sh = Screen.height;
        Color prevColor = GUI.color;

        GUI.color = new Color(0.02f, 0.03f, 0.05f, overlayAlpha);
        GUI.DrawTexture(new Rect(0f, 0f, sw, sh), whiteTex);

        // 100% toza, yozuvsiz, butun ekranli fotorealistik AAA rasm:
        if (backgroundTex != null)
        {
            GUI.color = new Color(1f, 1f, 1f, overlayAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), backgroundTex, ScaleMode.ScaleAndCrop);
        }

        // Eng pastki chetda faqat nozik zamonaviy progress chizig'i (hech qanday gap/matnsiz!):
        float barH = 5f;
        float barY = sh - 18f;
        float margin = Mathf.Clamp(sw * 0.04f, 28f, 64f);
        float barW = sw - margin * 2f;

        GUI.color = new Color(0.02f, 0.03f, 0.05f, 0.58f * overlayAlpha);
        GUI.DrawTexture(new Rect(0f, sh - 34f, sw, 34f), whiteTex);

        GUI.color = new Color(0.18f, 0.20f, 0.24f, 0.85f * overlayAlpha);
        GUI.DrawTexture(new Rect(margin, barY, barW, barH), whiteTex);

        GUI.color = new Color(0.98f, 0.78f, 0.26f, 0.96f * overlayAlpha);
        GUI.DrawTexture(new Rect(margin, barY, barW * Mathf.Clamp01(progress), barH), whiteTex);

        GUI.color = prevColor;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (whiteTex != null) Destroy(whiteTex);
    }
}
