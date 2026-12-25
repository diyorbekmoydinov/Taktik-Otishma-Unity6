using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Call of Duty uslubidagi [G] Frag Granata otish tizimi:
/// fizika bilan uchadi, miltillovchi qizil chiroq, 2.0 soniyadan keyin portlaydi va dushmanlarga zarar yetkazadi.
/// </summary>
public class TacticalGrenadeSystem : MonoBehaviour
{
    public const int MaxGrenades = 4;
    public const int MaxFlashbangs = 2;
    public const int MaxSmokeGrenades = 2;

    private static AudioClip explosionClip;
    private static AudioClip pinPullClip;
    private static AudioClip bounceClip;
    private static AudioClip flashBangClip;
    private static AudioClip flashRingClip;
    private static AudioClip smokeHissClip;
    private static Texture2D solidTex;
    private static Texture2D grenadeIconTex;
    private static GUIStyle hudStyle;
    private static Material oliveBodyMat;
    private static Material darkRibMat;
    private static Material yellowBandMat;
    private static Material brushedSteelMat;
    private static Material redLedMat;

    private int grenadesLeft = 4;
    private int flashbangsLeft = 2;
    private int smokeGrenadesLeft = 2;
    private float throwCooldown;
    private PlayerMovement player;
    private AudioSource audioSource;
    // Zero-GC HUD keshi (matn faqat son o'zgarganda quriladi):
    private int cachedFragN = -1;
    private int cachedFlashN = -1;
    private int cachedSmokeN = -1;
    private string fragHudText = "x4   [G] FRAG";
    private string flashHudText = "x2   [V] KO'R";
    private string smokeHudText = "x2   [B] TUTUN";

    public static void ResetGrenades(int count = 4)
    {
        TacticalGrenadeSystem sys = FindAnyObjectByType<TacticalGrenadeSystem>();
        if (sys != null)
        {
            sys.grenadesLeft = Mathf.Clamp(count, 0, MaxGrenades);
            sys.flashbangsLeft = MaxFlashbangs;
            sys.smokeGrenadesLeft = MaxSmokeGrenades;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        explosionClip = null;
        pinPullClip = null;
        bounceClip = null;
        flashBangClip = null;
        flashRingClip = null;
        smokeHissClip = null;
        solidTex = null;
        grenadeIconTex = null;
        hudStyle = null;
        oliveBodyMat = null;
        darkRibMat = null;
        yellowBandMat = null;
        brushedSteelMat = null;
        redLedMat = null;
        cachedCustomGrenadePrefab = null;
        searchedCustomGrenade = false;
        cachedGrenadePbrMats.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<TacticalGrenadeSystem>() != null) return;
        GameObject go = new GameObject("TacticalGrenadeSystem");
        go.AddComponent<TacticalGrenadeSystem>();
    }

    public static int AddGrenades(int count)
    {
        TacticalGrenadeSystem sys = FindAnyObjectByType<TacticalGrenadeSystem>();
        if (sys == null || count <= 0) return 0;
        int before = sys.grenadesLeft;
        sys.grenadesLeft = Mathf.Clamp(sys.grenadesLeft + count, 0, MaxGrenades);
        return sys.grenadesLeft - before;
    }

    void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;
        EnsureClips();
    }

    void Update()
    {
        if (throwCooldown > 0f) throwCooldown -= Time.deltaTime;

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsLocalDead || mgr.IsOverlayOpen))
        {
            return;
        }
        bool inVehicle = (FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying) ||
                         (mgr != null && mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle);
        if (inVehicle) return;

        if (player == null)
        {
            player = FindAnyObjectByType<PlayerMovement>();
            return;
        }

        bool fragKey = (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) || GamepadInput.FragPressed;
        bool flashKey = (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame) || GamepadInput.FlashPressed;
        bool smokeKey = (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame) || GamepadInput.SmokePressed;

        if (grenadesLeft > 0 && throwCooldown <= 0f && fragKey)
        {
            ThrowGrenade();
        }
        else if (flashbangsLeft > 0 && throwCooldown <= 0f && flashKey)
        {
            ThrowSpecialGrenade(true);
        }
        else if (smokeGrenadesLeft > 0 && throwCooldown <= 0f && smokeKey)
        {
            ThrowSpecialGrenade(false);
        }
    }

    private void ThrowGrenade()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        grenadesLeft--;
        throwCooldown = 0.75f;

        if (audioSource != null && pinPullClip != null)
        {
            audioSource.PlayOneShot(pinPullClip, 0.75f);
        }

        EnsureMaterials();

        GameObject gObj = new GameObject("M67_FragGrenade");
        gObj.transform.position = cam.transform.position + cam.transform.forward * 0.7f - cam.transform.up * 0.12f;
        gObj.transform.rotation = cam.transform.rotation * Quaternion.Euler(14f, 0f, -8f);

        SphereCollider col = gObj.AddComponent<SphereCollider>();
        col.radius = 0.085f;

        BuildRealisticGrenadeVisual(gObj.transform, out Renderer ledRend);

        // Miltillovchi qizil indikator
        GameObject beacon = new GameObject("BeaconLight");
        beacon.transform.SetParent(gObj.transform, false);
        beacon.transform.localPosition = new Vector3(0f, 0.11f, 0f);
        Light bLight = beacon.AddComponent<Light>();
        bLight.type = LightType.Point;
        bLight.color = new Color(1.0f, 0.22f, 0.12f);
        bLight.range = 3.5f;
        bLight.intensity = 2.2f;
        bLight.shadows = LightShadows.None;

        Rigidbody rb = gObj.AddComponent<Rigidbody>();
        rb.mass = 0.45f;
        rb.linearDamping = 0.25f;
        rb.angularDamping = 0.45f;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.linearVelocity = cam.transform.forward * 18.0f + Vector3.up * 4.2f;
        rb.angularVelocity = Random.insideUnitSphere * 11f;

        FragGrenadeProjectile proj = gObj.AddComponent<FragGrenadeProjectile>();
        proj.Init(explosionClip, bounceClip, bLight, ledRend);
    }

    private void ThrowSpecialGrenade(bool isFlash)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        if (isFlash) flashbangsLeft--;
        else smokeGrenadesLeft--;
        throwCooldown = 0.75f;

        if (audioSource != null && pinPullClip != null)
        {
            audioSource.PlayOneShot(pinPullClip, 0.75f);
        }

        EnsureMaterials();

        GameObject gObj = new GameObject(isFlash ? "M84_Flashbang" : "M18_SmokeGrenade");
        gObj.transform.position = cam.transform.position + cam.transform.forward * 0.7f - cam.transform.up * 0.12f;
        gObj.transform.rotation = cam.transform.rotation * Quaternion.Euler(14f, 0f, -8f);

        SphereCollider col = gObj.AddComponent<SphereCollider>();
        col.radius = 0.085f;

        BuildRealisticGrenadeVisual(gObj.transform, out Renderer ledRend, isFlash: isFlash, isSmoke: !isFlash);

        // Flashbang'da oq miltillovchi indikator (smoke'da chiroq yo'q — yashirin taktika):
        Light bLight = null;
        if (isFlash)
        {
            GameObject beacon = new GameObject("BeaconLight");
            beacon.transform.SetParent(gObj.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 0.11f, 0f);
            bLight = beacon.AddComponent<Light>();
            bLight.type = LightType.Point;
            bLight.color = new Color(1.0f, 0.98f, 0.92f);
            bLight.range = 3.5f;
            bLight.intensity = 2.2f;
            bLight.shadows = LightShadows.None;
        }

        Rigidbody rb = gObj.AddComponent<Rigidbody>();
        rb.mass = 0.5f;
        rb.linearDamping = 0.28f;
        rb.angularDamping = 0.45f;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.linearVelocity = cam.transform.forward * 16.5f + Vector3.up * 4.0f;
        rb.angularVelocity = Random.insideUnitSphere * 10f;

        if (isFlash)
        {
            FlashbangProjectile proj = gObj.AddComponent<FlashbangProjectile>();
            proj.Init(flashBangClip, flashRingClip, bLight);
        }
        else
        {
            SmokeGrenadeProjectile proj = gObj.AddComponent<SmokeGrenadeProjectile>();
            proj.Init(smokeHissClip);
        }
    }

    private static GameObject cachedCustomGrenadePrefab;
    private static bool searchedCustomGrenade;
    private static readonly Dictionary<string, Material> cachedGrenadePbrMats = new Dictionary<string, Material>(8);

    private static Material GetM67PartPbrMaterial(string partPrefix)
    {
        if (cachedGrenadePbrMats.TryGetValue(partPrefix, out Material existing) && existing != null)
        {
            return existing;
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(lit);
        mat.name = "M67_PBR_" + partPrefix;

        Texture2D albedo = Resources.Load<Texture2D>("Weapons/Grenade/Textures/" + partPrefix + "_albedo");
        Texture2D normal = Resources.Load<Texture2D>("Weapons/Grenade/Textures/" + partPrefix + "_normal");
        Texture2D metalSmooth = Resources.Load<Texture2D>("Weapons/Grenade/Textures/" + partPrefix + "_metalsmooth");
        Texture2D ao = Resources.Load<Texture2D>("Weapons/Grenade/Textures/" + partPrefix + "_ao");

        if (albedo != null)
        {
            mat.mainTexture = albedo;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (metalSmooth != null && mat.HasProperty("_MetallicGlossMap"))
        {
            mat.SetTexture("_MetallicGlossMap", metalSmooth);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        }
        else
        {
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.45f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.48f);
        }
        if (normal != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
        }
        if (ao != null && mat.HasProperty("_OcclusionMap"))
        {
            mat.SetTexture("_OcclusionMap", ao);
            if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.85f);
        }

        cachedGrenadePbrMats[partPrefix] = mat;
        return mat;
    }

    private static void ApplyM67PbrMaterials(GameObject root)
    {
        if (root == null) return;
        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            string prefix = "bomba";
            if (n.Contains("base")) prefix = "base";
            else if (n.Contains("gatilho")) prefix = "gatilho";
            else if (n.Contains("segurar")) prefix = "segurar";
            else if (n.Contains("pipe")) prefix = "pipe";
            else if (n.Contains("bomba")) prefix = "bomba";
            else continue;

            Material pbr = GetM67PartPbrMaterial(prefix);
            if (pbr != null)
            {
                r.sharedMaterial = pbr;
            }
        }
    }

    public static void BuildRealisticGrenadeVisual(Transform parent, out Renderer ledRend, bool isFlash = false, bool isSmoke = false)
    {
        EnsureMaterials();

        if (!isFlash && !isSmoke)
        {
            if (!searchedCustomGrenade)
            {
                searchedCustomGrenade = true;
                GameObject[] customList = Resources.LoadAll<GameObject>("Weapons/Grenade");
                if (customList != null && customList.Length > 0)
                {
                    cachedCustomGrenadePrefab = customList[0];
                }
            }
            if (cachedCustomGrenadePrefab != null)
            {
                GameObject meshObj = RealisticPropHelper.SpawnFittedByMaxDim(
                    parent,
                    "M67_RealGrenadeMesh",
                    cachedCustomGrenadePrefab,
                    0.18f,
                    Vector3.zero,
                    0f,
                    worldSpace: false,
                    groundBottom: false,
                    alignLongestHorizontalToZ: false,
                    addBoxCollider: false);
                ApplyM67PbrMaterials(meshObj);

                GameObject realLedObj = CreatePart(
                    parent,
                    "FuseLed",
                    PrimitiveType.Sphere,
                    new Vector3(0f, 0.11f, 0f),
                    Vector3.zero,
                    Vector3.one * 0.016f,
                    redLedMat);
                ledRend = realLedObj.GetComponent<Renderer>();
                return;
            }
        }

        if (isFlash || isSmoke)
        {
            // Zamonaviy harbiy silindrsimon M84 Flashbang yoki M18 Smoke granata:
            Material canMat = isFlash ? darkRibMat : oliveBodyMat;
            Material bandMat = isFlash ? brushedSteelMat : yellowBandMat;
            CreatePart(parent, "CanisterBody", PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.068f, 0.088f, 0.068f), canMat);
            CreatePart(parent, "CanisterBand", PrimitiveType.Cylinder, new Vector3(0f, 0.036f, 0f), Vector3.zero, new Vector3(0.071f, 0.014f, 0.071f), bandMat);
            CreatePart(parent, "CanisterTopCap", PrimitiveType.Cylinder, new Vector3(0f, 0.092f, 0f), Vector3.zero, new Vector3(0.056f, 0.010f, 0.056f), brushedSteelMat);
            CreatePart(parent, "SpoonTop", PrimitiveType.Cube, new Vector3(0.022f, 0.100f, 0f), new Vector3(0f, 0f, -10f), new Vector3(0.048f, 0.009f, 0.020f), brushedSteelMat);
            CreatePart(parent, "SpoonSide", PrimitiveType.Cube, new Vector3(0.046f, 0.028f, 0f), new Vector3(0f, 0f, 6f), new Vector3(0.009f, 0.118f, 0.020f), brushedSteelMat);
            CreatePart(parent, "PinRing", PrimitiveType.Cylinder, new Vector3(-0.036f, 0.090f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.032f, 0.005f, 0.032f), brushedSteelMat);
            GameObject spLed = CreatePart(parent, "FuseLed", PrimitiveType.Sphere, new Vector3(0f, 0.108f, 0f), Vector3.zero, Vector3.one * 0.016f, redLedMat);
            ledRend = spLed.GetComponent<Renderer>();
            if (isSmoke && ledRend != null) ledRend.enabled = false;
            return;
        }

        // 1. Zamonaviy M67 harbiy parcha-portlovchi granata (zaytun-po'lat oval korpus + sariq HE halqa + M213 detonator):
        CreatePart(parent, "BodyCore", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(0.115f, 0.145f, 0.115f), oliveBodyMat);

        // 2. Fragmentatsiya bo'laklari / "ananassimon" bo'rtmalar:
        for (int r = -1; r <= 1; r++)
        {
            float y = r * 0.028f;
            float ringRad = r == 0 ? 0.120f : 0.106f;
            CreatePart(parent, "FragRing_" + r, PrimitiveType.Cylinder, new Vector3(0f, y, 0f), Vector3.zero, new Vector3(ringRad, 0.008f, ringRad), darkRibMat);
        }
        for (int a = 0; a < 4; a++)
        {
            CreatePart(parent, "FragVBar_" + a, PrimitiveType.Cube, Vector3.zero, new Vector3(0f, a * 45f, 0f), new Vector3(0.122f, 0.095f, 0.014f), darkRibMat);
        }

        // 3. Sariq jangovar halqa (HE Frag belgisi):
        CreatePart(parent, "YellowHEBand", PrimitiveType.Cylinder, new Vector3(0f, 0.048f, 0f), Vector3.zero, new Vector3(0.092f, 0.009f, 0.092f), yellowBandMat);

        // 4. Po'lat detonator bo'yni va qopqog'i:
        CreatePart(parent, "FuseNeck", PrimitiveType.Cylinder, new Vector3(0f, 0.078f, 0f), Vector3.zero, new Vector3(0.046f, 0.020f, 0.046f), brushedSteelMat);
        CreatePart(parent, "FuseTopCap", PrimitiveType.Cylinder, new Vector3(0f, 0.100f, 0f), Vector3.zero, new Vector3(0.056f, 0.010f, 0.056f), brushedSteelMat);

        // 5. Xavfsizlik dastagi (rychag / safety spoon):
        CreatePart(parent, "SpoonTop", PrimitiveType.Cube, new Vector3(0.024f, 0.106f, 0f), new Vector3(0f, 0f, -12f), new Vector3(0.056f, 0.010f, 0.024f), brushedSteelMat);
        CreatePart(parent, "SpoonSide", PrimitiveType.Cube, new Vector3(0.064f, 0.042f, 0f), new Vector3(0f, 0f, 12f), new Vector3(0.011f, 0.118f, 0.024f), brushedSteelMat);

        // 6. Tortiladigan halqa (koltso) va qizil signal chirog'i:
        CreatePart(parent, "PinRing", PrimitiveType.Cylinder, new Vector3(-0.042f, 0.096f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.036f, 0.005f, 0.036f), brushedSteelMat);
        GameObject ledObj = CreatePart(parent, "FuseLed", PrimitiveType.Sphere, new Vector3(0f, 0.114f, 0f), Vector3.zero, Vector3.one * 0.018f, redLedMat);
        ledRend = ledObj.GetComponent<Renderer>();
    }

    private static GameObject CreatePart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.Euler(localEuler);
        obj.transform.localScale = localScale;
        Collider col = obj.GetComponent<Collider>();
        if (col != null) Destroy(col);
        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
        }
        return obj;
    }

    private static void EnsureMaterials()
    {
        if (oliveBodyMat != null) return;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        oliveBodyMat = MakeMat(sh, new Color(0.20f, 0.27f, 0.15f), 0.35f, 0.42f, false, Color.black);
        darkRibMat = MakeMat(sh, new Color(0.11f, 0.14f, 0.09f), 0.48f, 0.38f, false, Color.black);
        yellowBandMat = MakeMat(sh, new Color(0.92f, 0.74f, 0.14f), 0.20f, 0.55f, false, Color.black);
        brushedSteelMat = MakeMat(sh, new Color(0.62f, 0.65f, 0.68f), 0.85f, 0.65f, false, Color.black);
        redLedMat = MakeMat(sh, new Color(1.0f, 0.18f, 0.10f), 0.10f, 0.85f, true, new Color(2.4f, 0.25f, 0.12f));
    }

    private static Material MakeMat(Shader sh, Color col, float metallic, float smooth, bool emissive, Color emCol)
    {
        Material m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emissive && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emCol);
        }
        return m;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsPaused || mgr.IsLocalDead || mgr.IsOverlayOpen))
        {
            return;
        }
        bool inVehicle = (FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying) ||
                         (mgr != null && mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle);
        if (inVehicle) return;
        if (FlyableHelicopterController.ActiveFlyingInstance != null && FlyableHelicopterController.ActiveFlyingInstance.IsFlying)
        {
            return;
        }

        if (solidTex == null)
        {
            solidTex = new Texture2D(1, 1);
            solidTex.SetPixel(0, 0, Color.white);
            solidTex.Apply();
        }
        if (grenadeIconTex == null)
        {
            grenadeIconTex = CreateGrenadeHudIcon();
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

        const float w = 158f;
        const float h = 76f;
        float x = Screen.width - w - 18f;
        float y = Screen.height - 188f;

        GUI.color = new Color(0.03f, 0.08f, 0.14f, 0.84f);
        GUI.DrawTexture(new Rect(x, y, w, h), solidTex);
        GUI.color = grenadesLeft > 0 ? new Color(0.96f, 0.65f, 0.18f, 0.92f) : new Color(0.45f, 0.48f, 0.52f, 0.6f);
        GUI.DrawTexture(new Rect(x, y, 3f, h), solidTex);

        if (grenadeIconTex != null)
        {
            GUI.color = grenadesLeft > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(x + 8f, y + 25f, 26f, 26f), grenadeIconTex, ScaleMode.ScaleToFit, true);
        }

        if (grenadesLeft != cachedFragN) { cachedFragN = grenadesLeft; fragHudText = "x" + grenadesLeft + "   [G] FRAG"; }
        if (flashbangsLeft != cachedFlashN) { cachedFlashN = flashbangsLeft; flashHudText = "x" + flashbangsLeft + "   [V] KO'R"; }
        if (smokeGrenadesLeft != cachedSmokeN) { cachedSmokeN = smokeGrenadesLeft; smokeHudText = "x" + smokeGrenadesLeft + "   [B] TUTUN"; }

        GUI.color = Color.white;
        hudStyle.normal.textColor = grenadesLeft > 0 ? new Color(1.0f, 0.88f, 0.45f) : new Color(0.6f, 0.62f, 0.65f);
        GUI.Label(new Rect(x + 40f, y + 4f, w - 44f, 22f), fragHudText, hudStyle);
        hudStyle.normal.textColor = flashbangsLeft > 0 ? new Color(0.95f, 0.96f, 0.90f) : new Color(0.6f, 0.62f, 0.65f);
        GUI.Label(new Rect(x + 40f, y + 27f, w - 44f, 22f), flashHudText, hudStyle);
        hudStyle.normal.textColor = smokeGrenadesLeft > 0 ? new Color(0.72f, 0.80f, 0.88f) : new Color(0.6f, 0.62f, 0.65f);
        GUI.Label(new Rect(x + 40f, y + 50f, w - 44f, 22f), smokeHudText, hudStyle);
    }

    private static Texture2D CreateGrenadeHudIcon()
    {
        const int sz = 40;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[sz * sz];
        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 olive = new Color32(82, 110, 62, 255);
        Color32 oliveLight = new Color32(128, 160, 96, 255);
        Color32 oliveDark = new Color32(42, 56, 32, 255);
        Color32 yellow = new Color32(236, 188, 36, 255);
        Color32 steel = new Color32(185, 194, 204, 255);
        Color32 steelDark = new Color32(95, 102, 110, 255);

        float cx = sz * 0.48f;
        float cy = sz * 0.40f;

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Color32 c = clear;
                float dx = (x - cx) / 10.5f;
                float dy = (y - cy) / 13.0f;
                float oval = dx * dx + dy * dy;

                if (oval <= 1.0f)
                {
                    bool hSeam = Mathf.Abs(y - 11) <= 0 || Mathf.Abs(y - 16) <= 0 || Mathf.Abs(y - 21) <= 0;
                    bool vSeam = Mathf.Abs(x - 15) <= 0 || Mathf.Abs(x - 20) <= 0 || Mathf.Abs(x - 24) <= 0;
                    if (y >= 24 && y <= 26)
                    {
                        c = yellow;
                    }
                    else if (hSeam || vSeam)
                    {
                        c = oliveDark;
                    }
                    else
                    {
                        c = dx < -0.15f ? oliveLight : olive;
                    }
                }
                else if (y >= 28 && y <= 34 && x >= 16 && x <= 23)
                {
                    c = y >= 32 ? steel : steelDark;
                }
                else if (y >= 16 && y <= 32 && x >= 27 && x <= 29)
                {
                    c = steel; // Safety spoon
                }
                else
                {
                    float rx = x - 11.5f;
                    float ry = y - 31.5f;
                    float rDist = Mathf.Sqrt(rx * rx + ry * ry);
                    if (rDist >= 2.2f && rDist <= 4.0f)
                    {
                        c = steel; // Pull ring
                    }
                }

                px[y * sz + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    private static void EnsureClips()
    {
        if (bounceClip == null)
        {
            const int sr = 44100;
            const float dur = 0.12f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 36f);
                data[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * 820f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 1460f * t) * 0.35f) * env, -1f, 1f);
            }
            bounceClip = AudioClip.Create("GrenadeBounce", len, 1, sr, false);
            bounceClip.SetData(data, 0);
        }
        if (explosionClip == null)
        {
            const int sr = 44100;
            const float dur = 1.15f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(9012);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 4.2f);
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 28f, Mathf.Min(1f, t * 2.5f)) * t) * Mathf.Exp(-t * 5.8f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.14f);
                data[i] = Mathf.Clamp((sub * 0.72f + lp * 0.88f) * env, -1f, 1f);
            }
            explosionClip = AudioClip.Create("FragExplosion", len, 1, sr, false);
            explosionClip.SetData(data, 0);
        }

        if (pinPullClip == null)
        {
            const int sr = 44100;
            const float dur = 0.14f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 28f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1850f * t) * 0.35f * env;
            }
            pinPullClip = AudioClip.Create("GrenadePinPull", len, 1, sr, false);
            pinPullClip.SetData(data, 0);
        }
        if (flashBangClip == null)
        {
            // Flashbang portlashi: o'tkir baland chastotali "crack" + qisqa sub tiyillish:
            const int sr = 44100;
            const float dur = 0.42f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(3317);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 16f);
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 46f) * 0.95f;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(240f, 60f, t / dur) * t) * Mathf.Exp(-t * 18f) * 0.5f;
                data[i] = Mathf.Clamp((crack + thump) * env, -1f, 1f);
            }
            flashBangClip = AudioClip.Create("FlashbangDetonate", len, 1, sr, false);
            flashBangClip.SetData(data, 0);
        }
        if (flashRingClip == null)
        {
            // Ko'r bo'lgandagi eshitiruvchi "tinnitus" ring (3.4 kHz, 2.4 s so'nish):
            const int sr = 44100;
            const float dur = 2.4f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 1.9f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 3400f * t) * 0.42f * env;
            }
            flashRingClip = AudioClip.Create("FlashbangRing", len, 1, sr, false);
            flashRingClip.SetData(data, 0);
        }
        if (smokeHissClip == null)
        {
            // Tutun granatasi "hiss" ovozi (past chastotali filtrlangan shovqin, 2.6 s):
            const int sr = 44100;
            const float dur = 2.6f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(7712);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = t < 0.25f ? (t / 0.25f) : Mathf.Exp(-(t - 0.25f) * 1.6f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.10f);
                data[i] = Mathf.Clamp(lp * 0.6f * env, -1f, 1f);
            }
            smokeHissClip = AudioClip.Create("SmokeHiss", len, 1, sr, false);
            smokeHissClip.SetData(data, 0);
        }
    }
}

public class FragGrenadeProjectile : MonoBehaviour
{
    private const float FuseDuration = 2.0f;
    private const float BlastRadius = 7.8f;
    private const float MaxDamage = 175f;

    private float timer;
    private bool detonated;
    private AudioClip explosionClip;
    private AudioClip bounceClip;
    private Light beaconLight;
    private Renderer ledRenderer;
    private float nextBounceSoundTime;

    public void Init(AudioClip expClip, AudioClip clinkClip, Light light, Renderer led)
    {
        explosionClip = expClip;
        bounceClip = clinkClip;
        beaconLight = light;
        ledRenderer = led;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (detonated || Time.time < nextBounceSoundTime) return;
        if (collision.relativeVelocity.sqrMagnitude < 2.2f) return;
        nextBounceSoundTime = Time.time + 0.14f;
        if (bounceClip != null)
        {
            AudioSource.PlayClipAtPoint(bounceClip, transform.position, 0.55f);
        }
    }

    void Update()
    {
        if (detonated) return;
        timer += Time.deltaTime;

        float blinkFreq = timer > 1.3f ? 18f : 7f;
        bool on = Mathf.Sin(timer * blinkFreq) > 0f;
        if (beaconLight != null)
        {
            beaconLight.intensity = on ? 2.6f : 0.25f;
        }
        if (ledRenderer != null)
        {
            ledRenderer.enabled = on;
        }

        if (timer >= FuseDuration)
        {
            Detonate();
        }
    }

    private void Detonate()
    {
        detonated = true;
        Vector3 pos = transform.position;

        AudioClip realBlast = TacticalAudioBank.GetRocketExplodeClip() ?? explosionClip;
        if (realBlast != null)
        {
            AudioSource.PlayClipAtPoint(realBlast, pos, 1.0f);
        }
        CinematicAtmosphereController.TriggerExplosionPunch(0.85f);

        // Kamera silkinishi (masofaga qarab):
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            float camDist = Vector3.Distance(pos, mainCam.transform.position);
            float shake = Mathf.Clamp01(1f - camDist / 26f) * 1.45f;
            if (shake > 0.02f) PlayerCameraRig.AddCameraShake(shake);
        }

        Collider[] hits = Physics.OverlapSphere(pos, BlastRadius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<ArenaBotAgent> hitBots = new HashSet<ArenaBotAgent>();
        HashSet<LabMonsterAgent> hitMonsters = new HashSet<LabMonsterAgent>();
        HashSet<AutomatedSentryTurret> hitTurrets = new HashSet<AutomatedSentryTurret>();

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null) continue;

            ArenaBotAgent bot = c.GetComponentInParent<ArenaBotAgent>();
            if (bot != null && !bot.IsDead && hitBots.Add(bot))
            {
                float dist = Vector3.Distance(pos, bot.transform.position);
                float falloff = Mathf.Clamp01(1f - dist / BlastRadius);
                float dmg = MaxDamage * falloff;
                if (dmg > 8f)
                {
                    Vector3 dir = (bot.transform.position - pos).normalized;
                    bot.ApplyDamage(dmg, false, bot.transform.position + Vector3.up, -dir, dir, 22f * falloff);
                }
            }

            LabMonsterAgent monster = c.GetComponentInParent<LabMonsterAgent>();
            if (monster != null && !monster.IsDead && hitMonsters.Add(monster))
            {
                float dist = Vector3.Distance(pos, monster.transform.position);
                float dmg = MaxDamage * Mathf.Clamp01(1f - dist / BlastRadius);
                if (dmg > 8f)
                {
                    Vector3 dir = (monster.transform.position - pos).normalized;
                    monster.ApplyDamage(dmg, false, monster.transform.position + Vector3.up * 0.8f, -dir);
                }
            }

            BreakableLabGlass glass = c.GetComponent<BreakableLabGlass>();
            if (glass != null)
            {
                Vector3 dir = (c.transform.position - pos).normalized;
                glass.TakeDamage(150f, c.transform.position, -dir);
            }

            FlyingCombatDrone drone = c.GetComponentInParent<FlyingCombatDrone>();
            if (drone != null)
            {
                float dist = Vector3.Distance(pos, drone.transform.position);
                float dmg = MaxDamage * Mathf.Clamp01(1f - dist / BlastRadius);
                if (dmg > 8f)
                {
                    Vector3 dir = (drone.transform.position - pos).normalized;
                    drone.TakeDamage(dmg, drone.transform.position, -dir);
                }
            }

            AutomatedSentryTurret turret = c.GetComponentInParent<AutomatedSentryTurret>();
            if (turret != null && !turret.IsDestroyed && hitTurrets.Add(turret))
            {
                float dist = Vector3.Distance(pos, turret.transform.position);
                float dmg = MaxDamage * Mathf.Clamp01(1f - dist / BlastRadius);
                if (dmg > 8f)
                {
                    Vector3 dir = (turret.transform.position - pos).normalized;
                    turret.TakeDamage(dmg, turret.transform.position + Vector3.up * 0.7f, -dir);
                }
            }

            ExplosiveFuelBarrel barrel = c.GetComponentInParent<ExplosiveFuelBarrel>();
            if (barrel != null && !barrel.IsExploded)
            {
                barrel.TriggerChainIgnition(0.10f);
            }

            IDamageable idmg = c.GetComponent<IDamageable>() ?? c.GetComponentInParent<IDamageable>();
            if (idmg != null && !(idmg is BreakableLabGlass) && !(idmg is FlyingCombatDrone) && !(idmg is AutomatedSentryTurret) && !(idmg is ExplosiveFuelBarrel))
            {
                float dist = Vector3.Distance(pos, c.ClosestPoint(pos));
                float dmg = MaxDamage * Mathf.Clamp01(1f - dist / BlastRadius);
                if (dmg > 10f)
                {
                    Vector3 dir = (c.transform.position - pos).normalized;
                    idmg.TakeDamage(dmg, c.ClosestPoint(pos), -dir);
                }
            }
        }

        // Haqiqiy WarFX portlash (yoki zaxira sharcha/tutun) + uchuvchi shrapnel parchalari:
        bool spawnedWarFx = TacticalVfxBank.SpawnGrenadeExplosion(pos, 1.35f);
        if (!spawnedWarFx)
        {
            GameObject fx = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fx.name = "BlastFlash";
            fx.transform.position = pos;
            Destroy(fx.GetComponent<Collider>());
            fx.AddComponent<BlastFlashFade>();

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "BlastShockwave";
            ring.transform.position = pos + Vector3.up * 0.08f;
            Destroy(ring.GetComponent<Collider>());
            ring.AddComponent<BlastShockwaveRing>();

            for (int s = 0; s < 5; s++)
            {
                GameObject smoke = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                smoke.name = "BlastSmoke";
                smoke.transform.position = pos + new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(0.2f, 0.8f), Random.Range(-0.9f, 0.9f));
                Destroy(smoke.GetComponent<Collider>());
                smoke.AddComponent<BlastSmokePuff>();
            }
        }

        for (int k = 0; k < 14; k++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "BlastShrapnel";
            shard.transform.position = pos + Vector3.up * 0.18f;
            shard.transform.localScale = new Vector3(Random.Range(0.06f, 0.14f), Random.Range(0.05f, 0.11f), Random.Range(0.10f, 0.24f));
            Destroy(shard.GetComponent<Collider>());
            shard.AddComponent<BlastDebrisChunk>();
        }

        Destroy(gameObject);
    }
}

public class BlastFlashFade : MonoBehaviour
{
    private float age;
    private Material mat;
    private Light flashLight;

    void Awake()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            mat = r.material;
            mat.color = new Color(1.0f, 0.55f, 0.12f, 0.9f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1.0f, 0.45f, 0.08f) * 4.5f);
        }

        flashLight = gameObject.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1.0f, 0.58f, 0.18f);
        flashLight.range = 14f;
        flashLight.intensity = 6.5f;
        flashLight.shadows = LightShadows.None;
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / 0.28f);
        float s = Mathf.Lerp(0.4f, 6.2f, t);
        transform.localScale = Vector3.one * s;
        if (flashLight != null) flashLight.intensity = Mathf.Lerp(6.5f, 0f, t);
        if (age >= 0.28f) Destroy(gameObject);
    }
}

public class BlastShockwaveRing : MonoBehaviour
{
    private float age;
    private Material mat;

    void Awake()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            mat = r.material;
            mat.color = new Color(1.0f, 0.72f, 0.35f, 0.75f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1.0f, 0.55f, 0.15f) * 2.2f);
        }
        transform.localScale = new Vector3(0.5f, 0.03f, 0.5f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / 0.36f);
        float rad = Mathf.Lerp(0.6f, 14.5f, 1f - (1f - t) * (1f - t));
        transform.localScale = new Vector3(rad, 0.025f, rad);
        if (mat != null)
        {
            mat.SetColor("_EmissionColor", new Color(1.0f, 0.45f, 0.10f) * Mathf.Lerp(2.2f, 0f, t));
        }
        if (age >= 0.36f) Destroy(gameObject);
    }
}

public class BlastSmokePuff : MonoBehaviour
{
    private float age;
    private Vector3 drift;
    private float baseScale;

    void Awake()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            r.material.color = new Color(0.14f, 0.14f, 0.15f, 0.85f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        drift = new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(2.2f, 4.4f), Random.Range(-1.4f, 1.4f));
        baseScale = Random.Range(0.9f, 1.6f);
        transform.localScale = Vector3.one * baseScale;
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / 1.55f);
        transform.position += drift * (Time.deltaTime * (1f - t * 0.6f));
        transform.localScale = Vector3.one * Mathf.Lerp(baseScale, baseScale * 3.1f, t);
        if (age >= 1.55f) Destroy(gameObject);
    }
}

public class BlastDebrisChunk : MonoBehaviour
{
    private float age;
    private Vector3 vel;
    private Vector3 angVel;
    private float floorY;

    void Awake()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            bool fiery = Random.value < 0.6f;
            r.material.color = fiery ? new Color(1.0f, 0.45f, 0.08f) : new Color(0.22f, 0.22f, 0.24f);
            if (fiery)
            {
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", new Color(1.0f, 0.42f, 0.05f) * 2.8f);
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Vector2 xz = Random.insideUnitCircle.normalized * Random.Range(4.5f, 13.5f);
        vel = new Vector3(xz.x, Random.Range(4.2f, 10.5f), xz.y);
        angVel = Random.insideUnitSphere * 540f;
        floorY = transform.position.y - 0.15f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        vel.y -= 20f * dt;
        transform.position += vel * dt;
        transform.Rotate(angVel * dt, Space.Self);

        if (transform.position.y < floorY && vel.y < 0f)
        {
            Vector3 p = transform.position;
            p.y = floorY;
            transform.position = p;
            vel.y = -vel.y * 0.42f;
            vel.x *= 0.72f;
            vel.z *= 0.72f;
        }

        if (age >= 1.6f) Destroy(gameObject);
    }
}
