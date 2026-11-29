using UnityEngine;

/// <summary>
/// Yengil boshqaruv yordamchisi va jonli FPS ko'rsatkichi (Zero-GC OnGUI).
/// Matn faqat har 0.35 soniyada bir marta yangilanadi.
/// </summary>
public class MovementHintHud : MonoBehaviour
{
    public PlayerMovement playerMovement;
    public PlayerCameraRig cameraRig;

    private const string ControlsText = "WASD: Yurish | Shift: Yugurish | Space: Sakrash | C/Ctrl: Cho'kkalash | V: 1/3-shaxs | Esc: Kursor";

    private Texture2D solidTex;
    private GUIStyle statusStyle;
    private GUIStyle controlsStyle;

    private string cachedStatus = "FPS: --  |  3-shaxs  |  Tezlik: 0.0 m/s  |  Holat: Turish";
    private int frameCounter;
    private float sampleTimer;

    void Start()
    {
        if (playerMovement == null)
        {
            playerMovement = GetComponent<PlayerMovement>();
            if (playerMovement == null) playerMovement = FindFirstObjectByType<PlayerMovement>();
        }

        if (cameraRig == null)
        {
            cameraRig = GetComponent<PlayerCameraRig>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<PlayerCameraRig>();
        }

        solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        solidTex.SetPixel(0, 0, Color.white);
        solidTex.Apply();
    }

    void Update()
    {
        frameCounter++;
        sampleTimer += Time.unscaledDeltaTime;

        if (sampleTimer < 0.35f) return;

        int fps = Mathf.RoundToInt(frameCounter / Mathf.Max(0.001f, sampleTimer));
        frameCounter = 0;
        sampleTimer = 0f;

        float speed = playerMovement != null ? playerMovement.CurrentSpeed : 0f;
        string viewMode = (cameraRig != null && !cameraRig.IsThirdPerson) ? "1-shaxs" : "3-shaxs";
        string state = GetStateLabel();
        cachedStatus = $"FPS: {fps}  |  {viewMode}  |  Tezlik: {speed:F1} m/s  |  Holat: {state}";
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
    }

    private void EnsureStyles()
    {
        if (statusStyle != null) return;

        statusStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        statusStyle.normal.textColor = new Color(0.25f, 0.94f, 1.0f);

        controlsStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft
        };
        controlsStyle.normal.textColor = new Color(0.88f, 0.93f, 0.98f);
    }

    void OnGUI()
    {
        if (solidTex == null) return;
        EnsureStyles();

        const float x = 18f;
        const float y = 18f;
        const float w = 640f;
        const float h = 54f;

        GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.74f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = new Color(0.15f, 0.85f, 1.0f, 0.85f);
        GUI.DrawTexture(new Rect(x, y, 3f, h), solidTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(x + 12f, y + 6f, w - 20f, 22f), cachedStatus, statusStyle);
        GUI.Label(new Rect(x + 12f, y + 28f, w - 20f, 20f), ControlsText, controlsStyle);
    }
}
