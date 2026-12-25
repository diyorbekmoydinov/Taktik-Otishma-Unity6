using UnityEngine;

/// <summary>
/// Call of Duty uslubidagi Headshot va Kill Streak (Double Kill, Triple Kill, Unstoppable) bannerlari.
/// </summary>
public class KillStreakBannerHud : MonoBehaviour
{
    private static Texture2D solidTex;
    private static GUIStyle titleStyle;
    private static GUIStyle subStyle;

    private int streakCount;
    private float streakResetTimer;
    private string bannerTitle;
    private string bannerSub;
    private Color bannerColor = new Color(1f, 0.85f, 0.25f);
    private float bannerTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        solidTex = null;
        titleStyle = null;
        subStyle = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<KillStreakBannerHud>() != null) return;
        GameObject go = new GameObject("KillStreakBannerHud");
        go.AddComponent<KillStreakBannerHud>();
    }

    void OnEnable()
    {
        ArenaMatchManager.OnLocalHitFeedback += HandleHitFeedback;
    }

    void OnDisable()
    {
        ArenaMatchManager.OnLocalHitFeedback -= HandleHitFeedback;
    }

    private void HandleHitFeedback(bool isHeadshot, bool isKill)
    {
        if (!isKill) return;

        streakCount = streakResetTimer > 0f ? streakCount + 1 : 1;
        streakResetTimer = 5.5f;

        if (streakCount >= 5)
        {
            bannerTitle = "TO'XTATIB BO'LMAS! (UNSTOPPABLE)";
            bannerColor = new Color(1.0f, 0.28f, 0.18f);
        }
        else if (streakCount == 4)
        {
            bannerTitle = "MEGA KILL x4";
            bannerColor = new Color(1.0f, 0.45f, 0.12f);
        }
        else if (streakCount == 3)
        {
            bannerTitle = "TRIPLE KILL x3";
            bannerColor = new Color(1.0f, 0.72f, 0.15f);
        }
        else if (streakCount == 2)
        {
            bannerTitle = "DOUBLE KILL x2";
            bannerColor = new Color(0.98f, 0.88f, 0.30f);
        }
        else if (isHeadshot)
        {
            bannerTitle = "HEADSHOT!";
            bannerColor = new Color(1.0f, 0.32f, 0.25f);
        }
        else
        {
            return;
        }

        bannerSub = isHeadshot ? "+100 BOSHDAN ANIQLIK" : "+50 DUSHMAN YO'Q QILINDI";
        bannerTimer = 2.2f;
    }

    void Update()
    {
        if (streakResetTimer > 0f)
        {
            streakResetTimer -= Time.deltaTime;
            if (streakResetTimer <= 0f) streakCount = 0;
        }
        if (bannerTimer > 0f) bannerTimer -= Time.deltaTime;
    }

    void OnGUI()
    {
    }
}
