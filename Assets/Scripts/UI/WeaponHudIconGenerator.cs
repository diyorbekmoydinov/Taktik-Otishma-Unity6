using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Har bir qurolning haqiqiy 3D prefabidan bir martalik yon ko'rinish (studio) rasmchasini oluvchi
/// va haqiqiy metall avtomat o'qi / 12-kalibr drobovik patroni teksturalarini chizuvchi Zero-GC yordamchi.
/// </summary>
public static class WeaponHudIconGenerator
{
    private const int IconWidth = 256;
    private const int IconHeight = 96;
    private const int PreviewLayer = 30;

    private static readonly Texture2D[] weaponIcons = new Texture2D[10];
    private static readonly bool[] iconAttempted = new bool[10];
    private static int lastCaptureFrame = -1;
    private static int deferUntilFrame = -1;
    private static Texture2D rifleBulletTex;
    private static Texture2D shotgunShellTex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        for (int i = 0; i < weaponIcons.Length; i++)
        {
            weaponIcons[i] = null;
            iconAttempted[i] = false;
        }
        lastCaptureFrame = -1;
        deferUntilFrame = -1;
        rifleBulletTex = null;
        shotgunShellTex = null;
    }

    public static void DeferCapture(int frames = 6)
    {
        int target = Time.frameCount + Mathf.Max(1, frames);
        if (target > deferUntilFrame) deferUntilFrame = target;
    }

    public static Texture2D GetWeaponIcon(WeaponId id, bool allowCapture = false)
    {
        int idx = (int)id;
        if (idx <= 0 || idx >= weaponIcons.Length) return null;
        if (weaponIcons[idx] != null) return weaponIcons[idx];
        if (!allowCapture || iconAttempted[idx]) return null;
        // URP 17 da faqat normal kadrning Update bosqichida va qurol olish kadridan keyin Render() chaqirish:
        if (Time.frameCount < 3 || Time.frameCount < deferUntilFrame || Time.timeScale <= 0f || Time.frameCount - lastCaptureFrame < 4) return null;

        iconAttempted[idx] = true;
        WeaponSpec spec = WeaponCatalog.Get(id);
        if (string.IsNullOrEmpty(spec.PrefabResourcePath)) return null;

        GameObject prefab = Resources.Load<GameObject>(spec.PrefabResourcePath);
        if (prefab == null) return null;

        lastCaptureFrame = Time.frameCount;
        Texture2D tex = CaptureSideProfile(prefab, spec.DisplayName);
        if (tex == null)
        {
            return null;
        }
        weaponIcons[idx] = tex;
        return tex;
    }

    public static Texture2D GetRifleBulletTexture()
    {
        if (rifleBulletTex != null) return rifleBulletTex;

        const int w = 20;
        const int h = 56;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        tex.name = "HUD_RifleCartridge";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[w * h];
        Color32 clear = new Color32(0, 0, 0, 0);
        float cx = (w - 1) * 0.5f;

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1); // 0 = taglik, 1 = o'q uchi
            float halfWidth;
            int region; // 0=rim, 1=groove, 2=brass body, 3=shoulder, 4=neck, 5=copper bullet

            if (v < 0.07f)
            {
                halfWidth = 6.2f;
                region = 0;
            }
            else if (v < 0.12f)
            {
                halfWidth = 4.6f;
                region = 1;
            }
            else if (v < 0.56f)
            {
                halfWidth = 6.0f;
                region = 2;
            }
            else if (v < 0.63f)
            {
                float t = (v - 0.56f) / 0.07f;
                halfWidth = Mathf.Lerp(6.0f, 4.3f, t);
                region = 3;
            }
            else if (v < 0.71f)
            {
                halfWidth = 4.3f;
                region = 4;
            }
            else
            {
                float t = Mathf.Clamp01((v - 0.71f) / 0.29f);
                halfWidth = 4.3f * Mathf.Pow(1f - t, 0.68f);
                if (v > 0.96f) halfWidth *= (1f - (v - 0.96f) / 0.04f);
                region = 5;
            }

            for (int x = 0; x < w; x++)
            {
                float dx = x - cx;
                float absDx = Mathf.Abs(dx);
                if (absDx > halfWidth + 0.5f || halfWidth < 0.2f)
                {
                    px[y * w + x] = clear;
                    continue;
                }

                float edgeAlpha = Mathf.Clamp01((halfWidth + 0.5f - absDx) * 1.2f);
                float nx = Mathf.Clamp(dx / Mathf.Max(0.8f, halfWidth), -1f, 1f);
                float nz = Mathf.Sqrt(Mathf.Max(0.02f, 1f - nx * nx));

                // Chap-old tarafdan yoritish (silindrik 3D effekt):
                float diff = Mathf.Clamp01(0.42f + (-nx * 0.48f + nz * 0.65f) * 0.58f);
                float specGlow = Mathf.Pow(Mathf.Clamp01(-nx * 0.45f + nz * 0.89f), 14f);

                Color baseCol;
                if (region == 5)
                {
                    // Mis uchli o'q:
                    baseCol = new Color(0.84f, 0.46f, 0.22f);
                    specGlow *= 0.85f;
                }
                else if (region == 1)
                {
                    // Gilza osti ariqchasi (chuqurroq soya):
                    baseCol = new Color(0.46f, 0.34f, 0.14f);
                    specGlow *= 0.25f;
                }
                else if (region == 0)
                {
                    baseCol = new Color(0.76f, 0.58f, 0.24f);
                }
                else
                {
                    // Yaltiroq jez (latun) gilza:
                    baseCol = new Color(0.92f, 0.72f, 0.28f);
                }

                Color c = baseCol * diff + new Color(1.0f, 0.96f, 0.84f) * (specGlow * 0.55f);
                c.a = edgeAlpha;
                px[y * w + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, false);
        rifleBulletTex = tex;
        return tex;
    }

    public static Texture2D GetShotgunShellTexture()
    {
        if (shotgunShellTex != null) return shotgunShellTex;

        const int w = 24;
        const int h = 52;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        tex.name = "HUD_ShotgunShell";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[w * h];
        Color32 clear = new Color32(0, 0, 0, 0);
        float cx = (w - 1) * 0.5f;

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);
            float halfWidth = v < 0.07f ? 8.2f : (v > 0.94f ? Mathf.Lerp(7.8f, 6.2f, (v - 0.94f) / 0.06f) : 7.8f);
            bool isBrassBase = v < 0.32f;
            bool isCrimpRim = v > 0.90f;

            for (int x = 0; x < w; x++)
            {
                float dx = x - cx;
                float absDx = Mathf.Abs(dx);
                if (absDx > halfWidth + 0.5f)
                {
                    px[y * w + x] = clear;
                    continue;
                }

                float edgeAlpha = Mathf.Clamp01((halfWidth + 0.5f - absDx) * 1.2f);
                float nx = Mathf.Clamp(dx / halfWidth, -1f, 1f);
                float nz = Mathf.Sqrt(Mathf.Max(0.02f, 1f - nx * nx));

                float diff = Mathf.Clamp01(0.45f + (-nx * 0.48f + nz * 0.65f) * 0.58f);
                float specGlow = Mathf.Pow(Mathf.Clamp01(-nx * 0.45f + nz * 0.89f), 12f);

                Color baseCol;
                if (isBrassBase)
                {
                    // Pastki jez qalpoqcha:
                    baseCol = v < 0.07f ? new Color(0.80f, 0.62f, 0.25f) : new Color(0.92f, 0.74f, 0.30f);
                }
                else if (isCrimpRim)
                {
                    baseCol = new Color(0.55f, 0.10f, 0.09f);
                    specGlow *= 0.25f;
                }
                else
                {
                    // Qizil qovurg'ali plastik korpus:
                    float rib = Mathf.Sin(dx * 2.1f) * 0.06f;
                    baseCol = new Color(0.82f + rib, 0.14f, 0.12f);
                    specGlow *= 0.45f;
                }

                Color c = baseCol * diff + new Color(1.0f, 0.95f, 0.85f) * (specGlow * 0.45f);
                c.a = edgeAlpha;
                px[y * w + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, false);
        shotgunShellTex = tex;
        return tex;
    }

    private static Texture2D CaptureSideProfile(GameObject prefab, string debugName)
    {
        GameObject inst = Object.Instantiate(prefab, new Vector3(0f, -650f, 0f), Quaternion.identity);
        inst.name = "HudIconPreview_" + debugName;

        MonoBehaviour[] behaviours = inst.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null) behaviours[i].enabled = false;
        }
        Collider[] cols = inst.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null) Object.Destroy(cols[i]);
        }
        AudioReverbFilter[] reverbs = inst.GetComponentsInChildren<AudioReverbFilter>(true);
        for (int i = 0; i < reverbs.Length; i++)
        {
            if (reverbs[i] != null) Object.Destroy(reverbs[i]);
        }
        AudioSource[] audios = inst.GetComponentsInChildren<AudioSource>(true);
        for (int i = 0; i < audios.Length; i++)
        {
            if (audios[i] != null) Object.Destroy(audios[i]);
        }
        Light[] prefabLights = inst.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < prefabLights.Length; i++)
        {
            if (prefabLights[i] != null) Object.Destroy(prefabLights[i]);
        }
        Camera[] prefabCams = inst.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < prefabCams.Length; i++)
        {
            if (prefabCams[i] != null)
            {
                prefabCams[i].enabled = false;
                Object.Destroy(prefabCams[i]);
            }
        }
        AudioListener[] prefabListeners = inst.GetComponentsInChildren<AudioListener>(true);
        for (int i = 0; i < prefabListeners.Length; i++)
        {
            if (prefabListeners[i] != null)
            {
                prefabListeners[i].enabled = false;
                Object.Destroy(prefabListeners[i]);
            }
        }

        SetLayerRecursive(inst.transform, PreviewLayer);

        if (!TryComputeRendererBounds(inst, out Bounds bounds))
        {
            Object.Destroy(inst);
            return null;
        }

        // Qurolning eng uzun o'qi gorizontal (Z) bo'lib o'ngga qarashi uchun tekshiramiz:
        if (bounds.size.x > bounds.size.z * 1.15f)
        {
            inst.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            TryComputeRendererBounds(inst, out bounds);
        }

        GameObject camObj = new GameObject("HudIconStudioCam");
        Camera cam = camObj.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << PreviewLayer;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 16f;
        cam.allowHDR = false;
        cam.allowMSAA = false;

        UniversalAdditionalCameraData camData = camObj.GetComponent<UniversalAdditionalCameraData>();
        if (camData == null) camData = camObj.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = false;
        camData.antialiasing = AntialiasingMode.None;
        camData.requiresDepthTexture = false;
        camData.requiresColorTexture = false;

        float aspect = IconWidth / (float)IconHeight;
        float halfH = Mathf.Max(0.06f, bounds.extents.y * 1.28f);
        float halfW = Mathf.Max(0.12f, bounds.extents.z * 1.12f);
        cam.aspect = aspect;
        cam.orthographicSize = Mathf.Max(halfH, halfW / aspect);

        float camDist = Mathf.Max(1.8f, bounds.extents.x + 2.5f);
        camObj.transform.position = bounds.center + Vector3.right * camDist;
        camObj.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);

        // Studiya yoritgichlari (qurol konturlari va metall yaltirashi aniq chiqishi uchun):
        GameObject keyObj = new GameObject("HudIconKeyLight");
        Light keyLight = keyObj.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.color = new Color(1.0f, 0.98f, 0.95f);
        keyLight.intensity = 2.8f;
        keyLight.shadows = LightShadows.None;
        keyLight.cullingMask = 1 << PreviewLayer;
        keyObj.transform.rotation = Quaternion.Euler(28f, -135f, 0f);

        GameObject fillObj = new GameObject("HudIconFillLight");
        Light fillLight = fillObj.AddComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.color = new Color(0.78f, 0.90f, 1.0f);
        fillLight.intensity = 1.65f;
        fillLight.shadows = LightShadows.None;
        fillLight.cullingMask = 1 << PreviewLayer;
        fillObj.transform.rotation = Quaternion.Euler(-22f, -45f, 0f);

        RenderTexture rt = RenderTexture.GetTemporary(IconWidth, IconHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture prev = RenderTexture.active;
        Texture2D result = null;
        try
        {
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            result = new Texture2D(IconWidth, IconHeight, TextureFormat.RGBA32, false, false);
            result.name = "HUD_WeaponIcon_" + debugName;
            result.wrapMode = TextureWrapMode.Clamp;
            result.filterMode = FilterMode.Bilinear;
            result.ReadPixels(new Rect(0f, 0f, IconWidth, IconHeight), 0, 0);
            result.Apply(false, false);
        }
        catch
        {
            if (result != null) Object.Destroy(result);
            result = null;
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            Object.Destroy(keyObj);
            Object.Destroy(fillObj);
            Object.Destroy(camObj);
            Object.Destroy(inst);
        }

        return result;
    }

    private static void SetLayerRecursive(Transform root, int layer)
    {
        if (root == null) return;
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++)
        {
            SetLayerRecursive(root.GetChild(i), layer);
        }
    }

    private static bool TryComputeRendererBounds(GameObject root, out Bounds combined)
    {
        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        combined = new Bounds(root.transform.position, Vector3.zero);
        bool hasAny = false;
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null || !r.enabled) continue;
            if (r.name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) >= 0) { r.enabled = false; continue; }
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!hasAny)
            {
                combined = r.bounds;
                hasAny = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }
        return hasAny && combined.size.sqrMagnitude > 0.0001f;
    }
}
