using UnityEngine;

/// <summary>
/// Sci-Fi O'yin Ekrani (HUD):
/// - Dinamik neon nishon (Crosshair) va nishonga tekkanlik belgisi (Hitmarker X)
/// - Pastki o'ngda o'qlar soni va qayta o'qlash chizig'i
/// - Pastki chapda Jon va Energiya Qalqoni ko'rsatkichlari
/// </summary>
public class SciFiHud : MonoBehaviour
{
    public SciFiWeapon weapon;
    public HealthComponent playerHealth;

    private Texture2D solidTex;
    private GUIStyle titleStyle;
    private GUIStyle ammoStyle;
    private GUIStyle smallStyle;
    // Zero-GC kesh: matn faqat qiymat o'zgarganda qayta quriladi:
    private int cachedAmmoVal = -1;
    private int cachedMagVal = -1;
    private string cachedAmmoText = string.Empty;
    private int cachedHpVal = -1;
    private string cachedHpText = string.Empty;

    void Start()
    {
        if (weapon == null) weapon = FindAnyObjectByType<SciFiWeapon>();
        if (playerHealth == null) playerHealth = GetComponentInParent<HealthComponent>();

        solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        solidTex.SetPixel(0, 0, Color.white);
        solidTex.Apply();
    }

    void OnDestroy()
    {
        if (solidTex != null) Destroy(solidTex);
    }

    private void EnsureStyles()
    {
        if (ammoStyle != null) return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };
        titleStyle.normal.textColor = new Color(0.65f, 0.92f, 1f);

        ammoStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };
        ammoStyle.normal.textColor = Color.white;

        smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        smallStyle.normal.textColor = Color.white;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || solidTex == null) return;
        EnsureStyles();

        DrawCrosshair();
    }

    private void DrawCrosshair()
    {
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        float spread = weapon != null ? weapon.CurrentSpread : 1f;
        float gap = 5f + spread * 8f;
        float len = 9f;
        float thick = 2f;

        bool hitRecently = weapon != null && (Time.time - weapon.LastHitTime) <= 0.16f;
        GUI.color = hitRecently ? new Color(1f, 0.35f, 0.25f, 0.95f) : new Color(0.2f, 0.95f, 1f, 0.90f);

        GUI.DrawTexture(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), solidTex);
        GUI.DrawTexture(new Rect(cx - gap - len, cy - thick * 0.5f, len, thick), solidTex);
        GUI.DrawTexture(new Rect(cx + gap, cy - thick * 0.5f, len, thick), solidTex);
        GUI.DrawTexture(new Rect(cx - thick * 0.5f, cy - gap - len, thick, len), solidTex);
        GUI.DrawTexture(new Rect(cx - thick * 0.5f, cy + gap, thick, len), solidTex);
        GUI.color = Color.white;
    }

    private void DrawAmmoPanel()
    {
        if (weapon == null) return;

        float w = 230f;
        float h = 68f;
        float x = Screen.width - w - 22f;
        float y = Screen.height - h - 22f;

        GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.72f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x + 10f, y + 6f, w - 22f, 20f), weapon.weaponName.ToUpperInvariant(), titleStyle);

        if (weapon.IsReloading)
        {
            GUI.Label(new Rect(x + 10f, y + 26f, w - 22f, 34f), "QAYTA O'QLANMOQDA...", titleStyle);
            GUI.color = new Color(0.15f, 0.9f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(x + 12f, y + h - 8f, (w - 24f) * weapon.ReloadProgress, 4f), solidTex);
            GUI.color = Color.white;
        }
        else
        {
            if (weapon.CurrentAmmo != cachedAmmoVal || weapon.magazineSize != cachedMagVal)
            {
                cachedAmmoVal = weapon.CurrentAmmo;
                cachedMagVal = weapon.magazineSize;
                cachedAmmoText = cachedAmmoVal + " / " + cachedMagVal;
            }
            GUI.Label(new Rect(x + 10f, y + 24f, w - 22f, 38f), cachedAmmoText, ammoStyle);
        }
    }

    private void DrawHealthPanel()
    {
        if (playerHealth == null) return;

        float w = 230f;
        float h = 62f;
        float x = 22f;
        float y = Screen.height - h - 22f;

        GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.72f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);

        float hpFrac = Mathf.Clamp01(playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.maxHealth));
        float shFrac = playerHealth.maxShield > 0f ? Mathf.Clamp01(playerHealth.CurrentShield / playerHealth.maxShield) : 0f;

        // Energiya qalqoni (ko'k):
        GUI.color = new Color(0.1f, 0.2f, 0.3f, 0.9f);
        GUI.DrawTexture(new Rect(x + 12f, y + 12f, w - 24f, 14f), solidTex);
        GUI.color = new Color(0.2f, 0.85f, 1f, 0.95f);
        GUI.DrawTexture(new Rect(x + 12f, y + 12f, (w - 24f) * shFrac, 14f), solidTex);

        // Jon (yashil-qizil):
        GUI.color = new Color(0.2f, 0.1f, 0.1f, 0.9f);
        GUI.DrawTexture(new Rect(x + 12f, y + 34f, w - 24f, 16f), solidTex);
        GUI.color = Color.Lerp(new Color(0.95f, 0.25f, 0.25f), new Color(0.2f, 0.95f, 0.45f), hpFrac);
        GUI.DrawTexture(new Rect(x + 12f, y + 34f, (w - 24f) * hpFrac, 16f), solidTex);

        GUI.color = Color.white;
        int hpInt = Mathf.CeilToInt(playerHealth.CurrentHealth);
        if (hpInt != cachedHpVal)
        {
            cachedHpVal = hpInt;
            cachedHpText = "HP: " + hpInt;
        }
        GUI.Label(new Rect(x + 16f, y + 32f, 120f, 20f), cachedHpText, smallStyle);
    }
}
