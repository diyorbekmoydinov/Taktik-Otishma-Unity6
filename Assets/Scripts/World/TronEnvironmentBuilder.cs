using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// TRON: Legacy ("The Grid") uslubidagi protsedural muhit, neon panjara pol, osmon (skybox),
/// tuman, yoritish va URP Bloom post-processing tizimi (Zero-Setup, Zero-GC).
/// </summary>
public static class TronEnvironmentBuilder
{
    private static Texture2D cachedFloorAlbedo;
    private static Texture2D cachedFloorEmission;
    private static Texture2D cachedFloorNormal;
    private static Texture2D cachedFloorMask;
    private static Texture2D cachedWallAlbedo;
    private static Texture2D cachedWallEmission;
    private static Texture2D cachedWallNormal;
    private static Texture2D cachedWallMask;
    private static Texture2D cachedCoverAlbedo;
    private static Texture2D cachedCoverEmission;
    private static Texture2D cachedCoverNormal;
    private static Texture2D cachedCoverMask;
    private static readonly Material[] cachedSkyscraperMats = new Material[3];
    private static readonly Dictionary<int, Mesh> cachedTiledBoxMeshes = new Dictionary<int, Mesh>(16);
    private static Material cachedAviationBeaconMat;
    private static Material cachedDarkTrimMat;
    private static Material cachedSkyboxMat;
    private static Material cachedSunsetSkyboxMat;
    private static Texture2D cachedWetPuddleMask;
    private static Texture2D cachedHazardAlbedo;
    private static Texture2D cachedHazardNormal;
    private static Texture2D cachedLoadedYardTex;
    private static Texture2D cachedLoadedWallTex;
    private static Texture2D cachedLoadedConcreteNorTex;
    private static Texture2D cachedLoadedYardNorTex;
    private static Texture2D cachedLoadedWallNorTex;
    private static Texture2D cachedLoadedMetroFloorTex;
    private static Texture2D cachedLoadedMetroFloorNorTex;
    private static Texture2D cachedLoadedMetroPillarTex;
    private static Texture2D cachedLoadedMetroPillarNorTex;
    private static GameObject[] cachedRealSkylinePrefabs;

    private static readonly string[] RealSkylineTowerPaths =
    {
        "CityReal/Towers/glass-skyscraper-tower",
        "CityReal/Towers/modern-office-skyscraper",
        "CityReal/Towers/art-deco-skyscraper",
        "CityReal/Towers/glass-office-building",
        "CityReal/Towers/modern-office-building",
        "CityReal/Towers/mid-rise-office-building",
        "CityReal/Towers/brutalist-concrete-building",
        "CityReal/Residential/apartment-tower-block",
        "CityReal/Residential/hong-kong-apartment-tower",
        "CityReal/Commercial/hotel-building"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedFloorAlbedo = null;
        cachedFloorEmission = null;
        cachedFloorNormal = null;
        cachedFloorMask = null;
        cachedWallAlbedo = null;
        cachedWallEmission = null;
        cachedWallNormal = null;
        cachedWallMask = null;
        cachedCoverAlbedo = null;
        cachedCoverEmission = null;
        cachedCoverNormal = null;
        cachedCoverMask = null;
        for (int i = 0; i < cachedSkyscraperMats.Length; i++) cachedSkyscraperMats[i] = null;
        cachedTiledBoxMeshes.Clear();
        cachedAviationBeaconMat = null;
        cachedDarkTrimMat = null;
        cachedSkyboxMat = null;
        cachedSunsetSkyboxMat = null;
        cachedWetPuddleMask = null;
        cachedHazardAlbedo = null;
        cachedHazardNormal = null;
        cachedLoadedYardTex = null;
        cachedLoadedWallTex = null;
        cachedLoadedConcreteNorTex = null;
        cachedLoadedYardNorTex = null;
        cachedLoadedWallNorTex = null;
        cachedLoadedMetroFloorTex = null;
        cachedLoadedMetroFloorNorTex = null;
        cachedLoadedMetroPillarTex = null;
        cachedLoadedMetroPillarNorTex = null;
        cachedRealSkylinePrefabs = null;
    }

    public static void CreateTronFloorTextures(out Texture2D albedoTex, out Texture2D emissionTex)
    {
        if (cachedFloorAlbedo != null && cachedFloorEmission != null)
        {
            albedoTex = cachedFloorAlbedo;
            emissionTex = cachedFloorEmission;
            return;
        }

        const int size = 512;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        albedo.name = "TronGridFloor_Albedo";
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;

        Texture2D emission = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        emission.name = "TronGridFloor_Emission";
        emission.wrapMode = TextureWrapMode.Repeat;
        emission.filterMode = FilterMode.Trilinear;
        emission.anisoLevel = 8;

        Color32 baseDark = new Color32(163, 168, 173, 255);
        Color32[] aPixels = new Color32[size * size];
        Color32[] ePixels = new Color32[size * size];
        Color32[] mPixels = new Color32[size * size];
        float[] heights = new float[size * size];

        float subStep = size * 0.25f;

        for (int y = 0; y < size; y++)
        {
            float dyMajor = Mathf.Min(y, size - y);
            float mySub = y % subStep;
            float dySub = Mathf.Min(mySub, subStep - mySub);

            for (int x = 0; x < size; x++)
            {
                float dxMajor = Mathf.Min(x, size - x);
                float mxSub = x % subStep;
                float dxSub = Mathf.Min(mxSub, subStep - mxSub);

                float dMajor = Mathf.Min(dxMajor, dyMajor);
                float dSub = Mathf.Min(dxSub, dySub);

                // Yorug' me'moriy beton/tosh pol donadorligi:
                uint grainHash = HashUInt((uint)(x * 374761393 + y * 668265263));
                float grain = (((grainHash & 0xFFu) / 255f) - 0.5f) * 0.035f;
                uint patchHash = HashUInt((uint)((x >> 4) * 73856093 ^ (y >> 4) * 19349663));
                float blotch = (((patchHash & 0xFFu) / 255f) - 0.5f) * 0.025f;

                float majorSeam = Mathf.Clamp01(1f - dMajor / 2.2f);
                float majorBevel = Mathf.Clamp01(1f - Mathf.Abs(dMajor - 3.6f) / 1.8f);
                float subSeam = Mathf.Clamp01(1f - dSub / 1.1f);

                float r = baseDark.r / 255f + grain + blotch + majorBevel * 0.03f - majorSeam * 0.08f - subSeam * 0.03f;
                float g = baseDark.g / 255f + grain + blotch + majorBevel * 0.03f - majorSeam * 0.08f - subSeam * 0.03f;
                float b = baseDark.b / 255f + grain + blotch + majorBevel * 0.03f - majorSeam * 0.08f - subSeam * 0.03f;

                int idx = y * size + x;
                aPixels[idx] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                ePixels[idx] = new Color32(0, 0, 0, 255);

                heights[idx] = 0.65f + grain * 1.4f + blotch * 0.8f + majorBevel * 0.08f - majorSeam * 0.45f - subSeam * 0.20f;
                float seamMask = Mathf.Clamp01(majorSeam + subSeam * 0.6f);
                float smooth = Mathf.Lerp(0.46f + blotch * 1.6f, 0.12f, seamMask);
                byte smByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(smooth) * 255f);
                mPixels[idx] = new Color32(12, 12, 12, smByte);
            }
        }

        albedo.SetPixels32(aPixels);
        albedo.Apply(true, true);
        emission.SetPixels32(ePixels);
        emission.Apply(true, true);

        Texture2D maskTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        maskTex.name = "TronGridFloor_Mask";
        maskTex.wrapMode = TextureWrapMode.Repeat;
        maskTex.filterMode = FilterMode.Trilinear;
        maskTex.anisoLevel = 8;
        maskTex.SetPixels32(mPixels);
        maskTex.Apply(true, true);

        cachedFloorAlbedo = albedo;
        cachedFloorEmission = emission;
        cachedFloorNormal = BuildNormalFromHeight(heights, size, 2.8f, "TronGridFloor_Normal");
        cachedFloorMask = maskTex;
        albedoTex = albedo;
        emissionTex = emission;
    }

    public static void CreateTronWallPanelTextures(out Texture2D albedoTex, out Texture2D emissionTex)
    {
        if (cachedWallAlbedo != null && cachedWallEmission != null)
        {
            albedoTex = cachedWallAlbedo;
            emissionTex = cachedWallEmission;
            return;
        }

        const int size = 512;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        albedo.name = "TronWallPanel_Albedo";
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;

        Texture2D emission = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        emission.name = "TronWallPanel_Emission";
        emission.wrapMode = TextureWrapMode.Repeat;
        emission.filterMode = FilterMode.Trilinear;
        emission.anisoLevel = 8;

        Color32[] aPixels = new Color32[size * size];
        Color32[] ePixels = new Color32[size * size];
        Color32[] mPixels = new Color32[size * size];
        float[] heights = new float[size * size];

        float cellW = size * 0.25f;
        float cellH = size * 0.50f;

        for (int y = 0; y < size; y++)
        {
            float ly = y % cellH;
            float dyEdge = Mathf.Min(ly, cellH - ly);
            float hTraceDist = Mathf.Abs(y - size * 0.72f);

            for (int x = 0; x < size; x++)
            {
                float lx = x % cellW;
                float dxEdge = Mathf.Min(lx, cellW - lx);
                float seamDist = Mathf.Min(dxEdge, dyEdge);

                // Toza oppoq/kulrang me'moriy devor plitalari:
                uint grainHash = HashUInt((uint)(x * 2654435761u + (y >> 1) * 1597334677u));
                float grain = (((grainHash & 0xFFu) / 255f) - 0.5f) * 0.022f;
                uint patchHash = HashUInt((uint)((x >> 4) * 83492791 ^ (y >> 4) * 2971215073u));
                float wear = (((patchHash & 0xFFu) / 255f) - 0.5f) * 0.015f;
                float seamMask = Mathf.Clamp01(1f - seamDist / 3.2f);
                float bevelMask = Mathf.Clamp01(1f - Mathf.Abs(seamDist - 4.5f) / 2.2f);
                float ribBand = Mathf.Clamp01(1f - hTraceDist / 2.4f);

                float r = 0.860f + grain + wear + bevelMask * 0.025f - seamMask * 0.12f - ribBand * 0.05f;
                float g = 0.880f + grain + wear + bevelMask * 0.025f - seamMask * 0.12f - ribBand * 0.05f;
                float b = 0.900f + grain + wear + bevelMask * 0.025f - seamMask * 0.11f - ribBand * 0.05f;

                int idx = y * size + x;
                aPixels[idx] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                ePixels[idx] = new Color32(0, 0, 0, 255);

                heights[idx] = 0.70f + grain * 1.2f + bevelMask * 0.12f - seamMask * 0.50f - ribBand * 0.25f;
                float smooth = Mathf.Lerp(0.32f + wear * 2.0f, 0.10f, Mathf.Clamp01(seamMask + ribBand));
                byte smByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(smooth) * 255f);
                mPixels[idx] = new Color32(18, 18, 18, smByte);
            }
        }

        albedo.SetPixels32(aPixels);
        albedo.Apply(true, true);
        emission.SetPixels32(ePixels);
        emission.Apply(true, true);

        Texture2D maskTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        maskTex.name = "TronWallPanel_Mask";
        maskTex.wrapMode = TextureWrapMode.Repeat;
        maskTex.filterMode = FilterMode.Trilinear;
        maskTex.anisoLevel = 8;
        maskTex.SetPixels32(mPixels);
        maskTex.Apply(true, true);

        cachedWallAlbedo = albedo;
        cachedWallEmission = emission;
        cachedWallNormal = BuildNormalFromHeight(heights, size, 3.2f, "TronWallPanel_Normal");
        cachedWallMask = maskTex;
        albedoTex = albedo;
        emissionTex = emission;
    }

    public static void CreateTronCoverTextures(out Texture2D albedoTex, out Texture2D emissionTex)
    {
        if (cachedCoverAlbedo != null && cachedCoverEmission != null)
        {
            albedoTex = cachedCoverAlbedo;
            emissionTex = cachedCoverEmission;
            return;
        }

        const int size = 256;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        albedo.name = "TronCoverArmor_Albedo";
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;

        Texture2D emission = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        emission.name = "TronCoverArmor_Emission";
        emission.wrapMode = TextureWrapMode.Repeat;
        emission.filterMode = FilterMode.Trilinear;
        emission.anisoLevel = 8;

        Color32[] aPixels = new Color32[size * size];
        Color32[] ePixels = new Color32[size * size];
        Color32[] mPixels = new Color32[size * size];
        float[] heights = new float[size * size];

        for (int y = 0; y < size; y++)
        {
            float dyEdge = Mathf.Min(y, size - y);
            float bottomGlow = Mathf.Clamp01(1f - Mathf.Abs(y - 18f) / 2.2f);
            float topGlow = Mathf.Clamp01(1f - Mathf.Abs(y - (size - 18f)) / 2.2f);

            for (int x = 0; x < size; x++)
            {
                uint grainHash = HashUInt((uint)(x * 9187 + y * 5381));
                float grain = (((grainHash & 0xFFu) / 255f) - 0.5f) * 0.030f;
                float dxEdge = Mathf.Min(x, size - x);
                float frameDist = Mathf.Min(dxEdge, dyEdge);
                float chamfer = Mathf.Clamp01(1f - Mathf.Abs(frameDist - 8f) / 2.5f);
                float paintBand = Mathf.Clamp01(bottomGlow + topGlow) * (dxEdge > 14f ? 1f : 0f);

                bool nearCornerBolt =
                    (Mathf.Abs(x - 18f) < 3.5f || Mathf.Abs(x - (size - 18f)) < 3.5f) &&
                    (Mathf.Abs(y - 26f) < 3.5f || Mathf.Abs(y - (size - 26f)) < 3.5f);
                float boltBump = nearCornerBolt ? 0.22f : 0f;

                // Yorug' beton to'siq + xavfsizlik chizig'i:
                float r = 0.500f + grain + chamfer * 0.045f + paintBand * 0.14f - (nearCornerBolt ? 0.08f : 0f);
                float g = 0.530f + grain + chamfer * 0.045f + paintBand * 0.10f - (nearCornerBolt ? 0.08f : 0f);
                float b = 0.560f + grain + chamfer * 0.045f - paintBand * 0.04f - (nearCornerBolt ? 0.07f : 0f);

                int idx = y * size + x;
                aPixels[idx] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                ePixels[idx] = new Color32(0, 0, 0, 255);

                heights[idx] = 0.55f + grain * 1.5f + chamfer * 0.24f + boltBump - paintBand * 0.05f;
                byte metByte = (byte)Mathf.RoundToInt((nearCornerBolt ? 0.72f : 0.24f) * 255f);
                byte smByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(nearCornerBolt ? 0.58f : (0.34f + chamfer * 0.12f)) * 255f);
                mPixels[idx] = new Color32(metByte, metByte, metByte, smByte);
            }
        }

        albedo.SetPixels32(aPixels);
        albedo.Apply(true, true);
        emission.SetPixels32(ePixels);
        emission.Apply(true, true);

        Texture2D maskTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        maskTex.name = "TronCoverArmor_Mask";
        maskTex.wrapMode = TextureWrapMode.Repeat;
        maskTex.filterMode = FilterMode.Trilinear;
        maskTex.anisoLevel = 8;
        maskTex.SetPixels32(mPixels);
        maskTex.Apply(true, true);

        cachedCoverAlbedo = albedo;
        cachedCoverEmission = emission;
        cachedCoverNormal = BuildNormalFromHeight(heights, size, 3.0f, "TronCoverArmor_Normal");
        cachedCoverMask = maskTex;
        albedoTex = albedo;
        emissionTex = emission;
    }

    public static void GetFloorPbrMaps(out Texture2D normalTex, out Texture2D maskTex)
    {
        if (cachedFloorNormal == null || cachedFloorMask == null) CreateTronFloorTextures(out _, out _);
        normalTex = cachedFloorNormal;
        maskTex = cachedFloorMask;
    }

    public static void GetWallPbrMaps(out Texture2D normalTex, out Texture2D maskTex)
    {
        if (cachedWallNormal == null || cachedWallMask == null) CreateTronWallPanelTextures(out _, out _);
        normalTex = cachedWallNormal;
        maskTex = cachedWallMask;
    }

    public static void GetCoverPbrMaps(out Texture2D normalTex, out Texture2D maskTex)
    {
        if (cachedCoverNormal == null || cachedCoverMask == null) CreateTronCoverTextures(out _, out _);
        normalTex = cachedCoverNormal;
        maskTex = cachedCoverMask;
    }

    public static void ApplyPbrMaps(Material mat, Texture2D normalTex, Texture2D maskTex, Vector2 tiling, float bumpScale = 0.65f)
    {
        if (mat == null) return;
        mat.enableInstancing = true;
        if (normalTex != null && mat.HasProperty("_BumpMap"))
        {
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normalTex);
            mat.SetTextureScale("_BumpMap", tiling);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
        }
        if (maskTex != null && mat.HasProperty("_MetallicGlossMap"))
        {
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_MetallicGlossMap", maskTex);
            mat.SetTextureScale("_MetallicGlossMap", tiling);
        }
    }

    private static Texture2D BuildNormalFromHeight(float[] heights, int size, float strength, string texName)
    {
        Texture2D normalTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        normalTex.name = texName;
        normalTex.wrapMode = TextureWrapMode.Repeat;
        normalTex.filterMode = FilterMode.Trilinear;
        normalTex.anisoLevel = 8;

        Color32[] pixels = new Color32[size * size];
        int mask = size - 1;
        bool powerOfTwo = (size & mask) == 0;

        for (int y = 0; y < size; y++)
        {
            int ym = powerOfTwo ? ((y - 1) & mask) : (y - 1 + size) % size;
            int yp = powerOfTwo ? ((y + 1) & mask) : (y + 1) % size;

            for (int x = 0; x < size; x++)
            {
                int xm = powerOfTwo ? ((x - 1) & mask) : (x - 1 + size) % size;
                int xp = powerOfTwo ? ((x + 1) & mask) : (x + 1) % size;

                float tl = heights[ym * size + xm];
                float t  = heights[ym * size + x];
                float tr = heights[ym * size + xp];
                float l  = heights[y * size + xm];
                float r  = heights[y * size + xp];
                float bl = heights[yp * size + xm];
                float b  = heights[yp * size + x];
                float br = heights[yp * size + xp];

                float dX = (tr + 2f * r + br) - (tl + 2f * l + bl);
                float dY = (bl + 2f * b + br) - (tl + 2f * t + tr);

                Vector3 n = new Vector3(-dX * strength, -dY * strength, 1f).normalized;
                byte nr = (byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f);
                byte ng = (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f);
                byte nb = (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(nr, ng, nb, 255);
            }
        }

        normalTex.SetPixels32(pixels);
        normalTex.Apply(true, true);
        return normalTex;
    }

    public static Material CreateTronSkyboxMaterial()
    {
        if (cachedSkyboxMat != null) return cachedSkyboxMat;

        Shader skyShader = Shader.Find("Skybox/6 Sided");
        if (skyShader == null)
        {
            Shader procShader = Shader.Find("Skybox/Procedural");
            if (procShader != null)
            {
                Material fallback = new Material(procShader);
                if (fallback.HasProperty("_SkyTint")) fallback.SetColor("_SkyTint", new Color(0.01f, 0.05f, 0.12f));
                if (fallback.HasProperty("_GroundColor")) fallback.SetColor("_GroundColor", new Color(0.005f, 0.015f, 0.03f));
                if (fallback.HasProperty("_Exposure")) fallback.SetFloat("_Exposure", 0.9f);
                cachedSkyboxMat = fallback;
                return cachedSkyboxMat;
            }
            return null;
        }

        Material skyMat = new Material(skyShader);
        skyMat.name = "TronGrid_Skybox";
        // MUHIM: Skybox/6 Sided rangni 2 * _Tint ga ko'paytiradi!
        if (skyMat.HasProperty("_Tint")) skyMat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f));
        if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.0f);

        Texture2D front = CreateSkySideFace(11);
        Texture2D back = CreateSkySideFace(23);
        Texture2D left = CreateSkySideFace(37);
        Texture2D right = CreateSkySideFace(53);
        Texture2D up = CreateSkyUpFace();
        Texture2D down = CreateSkyDownFace();

        skyMat.SetTexture("_FrontTex", front);
        skyMat.SetTexture("_BackTex", back);
        skyMat.SetTexture("_LeftTex", left);
        skyMat.SetTexture("_RightTex", right);
        skyMat.SetTexture("_UpTex", up);
        skyMat.SetTexture("_DownTex", down);

        cachedSkyboxMat = skyMat;
        return cachedSkyboxMat;
    }

    private static Texture2D CreateSkySideFace(int seedOffset)
    {
        const int size = 512;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];

        // Ufqdagi uzoq megapolis siluetlari uchun protsedural balandliklar:
        int colCount = 36;
        int colW = Mathf.Max(1, size / colCount);
        float[] towerH = new float[colCount];
        for (int c = 0; c < colCount; c++)
        {
            uint h = HashUInt((uint)(c * 73 + seedOffset * 199));
            float norm = (h & 0xFFu) / 255f;
            towerH[c] = (norm > 0.35f) ? Mathf.Lerp(0.05f, 0.28f, norm) : 0.03f;
        }

        Color zenith = new Color(0.16f, 0.36f, 0.68f);
        Color midSky = new Color(0.44f, 0.64f, 0.86f);
        Color horizonGlow = new Color(0.84f, 0.88f, 0.92f);
        Color cloudLit = new Color(0.96f, 0.95f, 0.91f);
        Color cloudShade = new Color(0.68f, 0.74f, 0.82f);

        bool sunSide = (seedOffset == 11 || seedOffset == 53);
        float sunAzimuthU = (seedOffset == 11) ? 0.72f : 0.28f;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1);
            float aboveHoriz = Mathf.Clamp01((v - 0.46f) / 0.54f);
            float horizBand = Mathf.Exp(-Mathf.Abs(v - 0.50f) * 6.0f);

            Color bg = Color.Lerp(midSky, zenith, Mathf.Pow(aboveHoriz, 0.62f));
            bg = Color.Lerp(bg, horizonGlow, horizBand * 0.80f);
            if (v < 0.47f)
            {
                float groundFade = Mathf.Clamp01((0.47f - v) / 0.25f);
                bg = Color.Lerp(bg, new Color(0.50f, 0.53f, 0.57f), groundFade * 0.88f);
            }

            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                Color finalCol = bg;
                int cIdx = Mathf.Clamp(x / colW, 0, colCount - 1);
                int lx = x % colW;
                float bTop = 0.50f + towerH[cIdx] * 0.42f;
                if (v >= 0.48f && v <= bTop)
                {
                    finalCol = new Color(0.44f, 0.50f, 0.58f);
                    if (lx <= 1 || lx >= colW - 2)
                    {
                        finalCol = new Color(0.52f, 0.58f, 0.66f);
                    }
                }
                else if (v > bTop)
                {
                    // Yumshoq ko'p-oktavali tabiiy bulut tolalari:
                    float n = SampleFbm2D(u * 4.5f + seedOffset * 1.3f, v * 9.0f, seedOffset);
                    float cloudMask = Mathf.SmoothStep(0.46f, 0.80f, n) * Mathf.Clamp01((v - 0.50f) * 4.0f);
                    float litFactor = Mathf.SmoothStep(0.45f, 0.85f, SampleSmoothNoise2D(u * 6f + 0.1f, v * 10f + 0.15f, seedOffset + 7));
                    Color cloudCol = Color.Lerp(cloudShade, cloudLit, litFactor);
                    finalCol = Color.Lerp(finalCol, cloudCol, cloudMask * 0.72f);

                    if (sunSide && v < 0.82f)
                    {
                        float dx = u - sunAzimuthU;
                        float dy = (v - 0.62f) * 1.4f;
                        float sunGlow = Mathf.Exp(-(dx * dx + dy * dy) * 7.5f);
                        finalCol = Color.Lerp(finalCol, new Color(1.0f, 0.95f, 0.84f), sunGlow * 0.42f);
                    }
                }

                pixels[y * size + x] = finalCol;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D CreateSkyUpFace()
    {
        const int size = 512;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        Color zenith = new Color(0.16f, 0.36f, 0.68f);
        Color cloudLit = new Color(0.95f, 0.95f, 0.93f);

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                float n = SampleFbm2D(u * 4.2f + 1.7f, v * 4.2f + 3.1f, 91);
                float cloudMask = Mathf.SmoothStep(0.50f, 0.82f, n);
                Color c = Color.Lerp(zenith, cloudLit, cloudMask * 0.58f);
                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D CreateSkyDownFace()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32 groundCol = new Color(0.52f, 0.56f, 0.61f);
        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = groundCol;

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    public static Material GetSkyscraperMaterial()
    {
        return GetSkyscraperVariantMaterial(0);
    }

    public static Material GetSkyscraperVariantMaterial(int variantIdx)
    {
        int idx = Mathf.Abs(variantIdx) % cachedSkyscraperMats.Length;
        if (cachedSkyscraperMats[idx] != null) return cachedSkyscraperMats[idx];

        const int size = 512;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        albedo.name = "CitySkyscraper_Albedo_V" + idx;
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;

        Texture2D emission = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        emission.name = "CitySkyscraper_Emission_V" + idx;
        emission.wrapMode = TextureWrapMode.Repeat;
        emission.filterMode = FilterMode.Trilinear;
        emission.anisoLevel = 8;

        Texture2D maskTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        maskTex.name = "CitySkyscraper_Mask_V" + idx;
        maskTex.wrapMode = TextureWrapMode.Repeat;
        maskTex.filterMode = FilterMode.Trilinear;
        maskTex.anisoLevel = 8;

        Color32[] aPixels = new Color32[size * size];
        Color32[] ePixels = new Color32[size * size];
        Color32[] mPixels = new Color32[size * size];
        float[] heights = new float[size * size];

        Color frameBase = idx == 0
            ? new Color(0.14f, 0.15f, 0.17f)
            : (idx == 1 ? new Color(0.64f, 0.60f, 0.54f) : new Color(0.18f, 0.20f, 0.24f));
        float frameMet = idx == 1 ? 0.06f : (idx == 0 ? 0.68f : 0.72f);
        float frameSmooth = idx == 1 ? 0.18f : (idx == 0 ? 0.38f : 0.42f);

        Color glassBase = idx == 0
            ? new Color(0.06f, 0.09f, 0.12f)
            : (idx == 1 ? new Color(0.10f, 0.14f, 0.17f) : new Color(0.08f, 0.15f, 0.23f));
        float glassMet = idx == 1 ? 0.55f : (idx == 0 ? 0.72f : 0.68f);
        float glassSmooth = idx == 1 ? 0.90f : (idx == 0 ? 0.95f : 0.94f);

        int cols = 8;
        int rows = 16;
        int cw = size / cols;
        int rh = size / rows;

        for (int y = 0; y < size; y++)
        {
            int rowIdx = y / rh;
            int ry = y % rh;
            bool isSpandrel = ry < 7 || ry >= rh - 4;
            bool isSillBevel = ry == 7 || ry == rh - 5;

            for (int x = 0; x < size; x++)
            {
                int colIdx = x / cw;
                int rx = x % cw;
                bool isMullion = rx < 7 || rx >= cw - 6;
                bool isSideBevel = rx == 7 || rx == cw - 7;

                uint grainHash = HashUInt((uint)(x * 48611 + y * 91237 + idx * 7919));
                float grain = (((grainHash & 0xFFu) / 255f) - 0.5f) * 0.024f;

                int pIdx = y * size + x;
                if (isSpandrel || isMullion)
                {
                    float seamShadow = (rx == 0 || ry == 0) ? -0.06f : 0f;
                    Color fc = new Color(
                        Mathf.Clamp01(frameBase.r + grain + seamShadow),
                        Mathf.Clamp01(frameBase.g + grain + seamShadow),
                        Mathf.Clamp01(frameBase.b + grain + seamShadow), 1f);
                    aPixels[pIdx] = fc;
                    ePixels[pIdx] = new Color32(0, 0, 0, 255);
                    heights[pIdx] = 0.86f + grain * 0.8f + seamShadow * 2f;

                    byte metB = (byte)Mathf.RoundToInt(frameMet * 255f);
                    byte smB = (byte)Mathf.RoundToInt(frameSmooth * 255f);
                    mPixels[pIdx] = new Color32(metB, metB, metB, smB);
                }
                else
                {
                    uint winHash = HashUInt((uint)(colIdx * 733 + rowIdx * 2311 + idx * 4999));
                    float tint = ((winHash & 0xFFu) / 255f) * 0.09f;
                    bool isLitOffice = ((winHash >> 8) % 11u) < 2u;
                    bool hasBlinds = ((winHash >> 12) % 3u) == 0u && ry > rh * 0.58f;
                    float blindStripe = hasBlinds ? (0.04f + 0.025f * ((ry & 1) == 0 ? 1f : 0f)) : 0f;
                    float vNorm = ry / (float)rh;
                    float skyRefl = Mathf.Pow(vNorm, 1.35f) * 0.16f;
                    float sunGlint = ((winHash >> 14) % 9u) == 0u ? (0.06f + vNorm * 0.08f) : 0f;

                    Color gc = new Color(
                        Mathf.Clamp01(glassBase.r + tint * 0.5f + skyRefl * 0.75f + sunGlint + blindStripe),
                        Mathf.Clamp01(glassBase.g + tint * 0.6f + skyRefl * 0.95f + sunGlint + blindStripe),
                        Mathf.Clamp01(glassBase.b + tint * 0.9f + skyRefl * 1.25f + sunGlint * 0.9f + blindStripe * 0.8f), 1f);

                    if (isSideBevel || isSillBevel)
                    {
                        gc *= 0.72f;
                        gc.a = 1f;
                    }

                    aPixels[pIdx] = gc;

                    if (isLitOffice && !hasBlinds)
                    {
                        float warmGlow = 0.16f + 0.14f * (1f - (ry / (float)rh));
                        ePixels[pIdx] = new Color(warmGlow * 1.10f, warmGlow * 0.96f, warmGlow * 0.76f, 1f);
                    }
                    else
                    {
                        ePixels[pIdx] = new Color32(0, 0, 0, 255);
                    }

                    heights[pIdx] = (isSideBevel || isSillBevel) ? 0.45f : 0.20f;
                    byte metB = (byte)Mathf.RoundToInt(glassMet * 255f);
                    byte smB = (byte)Mathf.RoundToInt(glassSmooth * 255f);
                    mPixels[pIdx] = new Color32(metB, metB, metB, smB);
                }
            }
        }

        albedo.SetPixels32(aPixels);
        albedo.Apply(true, true);
        emission.SetPixels32(ePixels);
        emission.Apply(true, true);
        maskTex.SetPixels32(mPixels);
        maskTex.Apply(true, true);
        Texture2D normalTex = BuildNormalFromHeight(heights, size, 3.4f, "CitySkyscraper_Normal_V" + idx);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        Material mat = new Material(lit);
        mat.name = "CitySkyscraper_Mat_V" + idx;
        mat.enableInstancing = true;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
        if (mat.HasProperty("_EmissionMap"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", emission);
        }
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1.0f);
        ApplyPbrMaps(mat, normalTex, maskTex, Vector2.one, 0.85f);

        cachedSkyscraperMats[idx] = mat;
        return mat;
    }

    public static void CombineStaticBatchSafely(IList<GameObject> candidates, GameObject batchRoot)
    {
        if (candidates == null || candidates.Count == 0 || batchRoot == null) return;

        List<GameObject> valid = new List<GameObject>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            GameObject go = candidates[i];
            if (go == null) continue;
            MeshFilter mf = go.GetComponent<MeshFilter>();
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) continue;
            Mesh mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            go.isStatic = true;
            valid.Add(go);
        }

        if (valid.Count > 1)
        {
            StaticBatchingUtility.Combine(valid.ToArray(), batchRoot);
        }
    }

    private static Mesh GetOrCreateTiledCubeMesh(int tileX, int tileY)
    {
        int key = (tileX << 16) ^ tileY;
        if (cachedTiledBoxMeshes.TryGetValue(key, out Mesh existing) && existing != null)
        {
            return existing;
        }

        Mesh mesh = new Mesh();
        mesh.name = $"TiledCube_{tileX}x{tileY}";

        const float h = 0.5f;
        Vector3[] verts =
        {
            // -Z
            new Vector3(-h, -h, -h), new Vector3(-h,  h, -h), new Vector3( h,  h, -h), new Vector3( h, -h, -h),
            // +Z
            new Vector3( h, -h,  h), new Vector3( h,  h,  h), new Vector3(-h,  h,  h), new Vector3(-h, -h,  h),
            // -X
            new Vector3(-h, -h,  h), new Vector3(-h,  h,  h), new Vector3(-h,  h, -h), new Vector3(-h, -h, -h),
            // +X
            new Vector3( h, -h, -h), new Vector3( h,  h, -h), new Vector3( h,  h,  h), new Vector3( h, -h,  h),
            // +Y
            new Vector3(-h,  h, -h), new Vector3(-h,  h,  h), new Vector3( h,  h,  h), new Vector3( h,  h, -h),
            // -Y
            new Vector3(-h, -h,  h), new Vector3(-h, -h, -h), new Vector3( h, -h, -h), new Vector3( h, -h,  h)
        };

        float tx = tileX;
        float ty = tileY;
        Vector2[] uvs =
        {
            new Vector2(0f, 0f), new Vector2(0f, ty), new Vector2(tx, ty), new Vector2(tx, 0f),
            new Vector2(0f, 0f), new Vector2(0f, ty), new Vector2(tx, ty), new Vector2(tx, 0f),
            new Vector2(0f, 0f), new Vector2(0f, ty), new Vector2(tx, ty), new Vector2(tx, 0f),
            new Vector2(0f, 0f), new Vector2(0f, ty), new Vector2(tx, ty), new Vector2(tx, 0f),
            new Vector2(0f, 0f), new Vector2(0f, tx), new Vector2(tx, tx), new Vector2(tx, 0f),
            new Vector2(0f, 0f), new Vector2(0f, tx), new Vector2(tx, tx), new Vector2(tx, 0f)
        };

        int[] tris =
        {
            0, 1, 2,   0, 2, 3,
            4, 5, 6,   4, 6, 7,
            8, 9, 10,  8, 10, 11,
            12, 13, 14, 12, 14, 15,
            16, 17, 18, 16, 18, 19,
            20, 21, 22, 20, 22, 23
        };

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        // StaticBatchingUtility uchun isReadable=true qolishi shart (UploadMeshData(true) ishlatmaymiz)
        cachedTiledBoxMeshes[key] = mesh;
        return mesh;
    }

    public static GameObject BuildSkyscraperRing(Transform parent, Vector4[] towers, Material concreteCapMat)
    {
        return BuildSkyscraperRing(parent, towers, concreteCapMat, -12f, false);
    }

    private static GameObject[] GetRealSkylinePrefabs()
    {
        if (cachedRealSkylinePrefabs != null) return cachedRealSkylinePrefabs;
        List<GameObject> loaded = new List<GameObject>(RealSkylineTowerPaths.Length);
        for (int i = 0; i < RealSkylineTowerPaths.Length; i++)
        {
            GameObject p = Resources.Load<GameObject>(RealSkylineTowerPaths[i]);
            if (p != null) loaded.Add(p);
        }
        cachedRealSkylinePrefabs = loaded.ToArray();
        return cachedRealSkylinePrefabs;
    }

    /// <summary>
    /// Kodda yasalgan quti-binolar o'rniga 100% HAQIQIY fotorealistik 3D GLB osmono'par binolarni
    /// Arena va Metro atrofiga 60 FPS GPU-instancing rejimida joylashtiradi.
    /// </summary>
    public static GameObject BuildSkyscraperRing(Transform parent, Vector4[] towers, Material concreteCapMat, float groundBaseY, bool addColliders)
    {
        if (parent == null || towers == null || towers.Length == 0) return null;

        Transform skyRoot = new GameObject("City_RealSkyline").transform;
        skyRoot.SetParent(parent, false);

        GameObject[] realPrefabs = GetRealSkylinePrefabs();
        if (realPrefabs == null || realPrefabs.Length == 0)
        {
            return skyRoot.gameObject;
        }

        for (int i = 0; i < towers.Length; i++)
        {
            Vector4 t = towers[i];
            float footprint = Mathf.Clamp(t.z * 1.95f, 24f, 48f);
            float targetH = Mathf.Clamp(t.w * 0.68f, 34f, 96f);
            float yaw = ((i * 90f) + ((i % 3 == 0) ? 18f : 0f)) % 360f;
            GameObject prefab = realPrefabs[i % realPrefabs.Length];

            GameObject holder = new GameObject("RealSkylineTower_" + i);
            holder.transform.SetParent(skyRoot, false);
            holder.transform.localPosition = new Vector3(t.x, groundBaseY, t.y);
            holder.transform.localRotation = Quaternion.identity;

            GameObject pivot = new GameObject("Pivot");
            pivot.transform.SetParent(holder.transform, false);
            pivot.transform.localPosition = Vector3.zero;
            pivot.transform.localRotation = Quaternion.identity;
            pivot.transform.localScale = Vector3.one;

            GameObject inst = Object.Instantiate(prefab, pivot.transform);
            inst.transform.localPosition = Vector3.zero;
            RealisticPropHelper.StripNonVisualComponents(inst, removeColliders: true);

            if (TryComputeExactBounds(inst, out Bounds b))
            {
                if (b.size.y < Mathf.Max(b.size.x, b.size.z) * 0.20f)
                {
                    pivot.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                    TryComputeExactBounds(inst, out b);
                }

                float curHoriz = Mathf.Max(0.4f, Mathf.Max(b.size.x, b.size.z));
                float curH = Mathf.Max(0.4f, b.size.y);
                float scaleXZ = footprint / curHoriz;
                float scaleY = Mathf.Clamp(targetH / curH, scaleXZ * 0.92f, scaleXZ * 1.62f);
                pivot.transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);

                if (TryComputeExactBounds(inst, out Bounds fb))
                {
                    pivot.transform.position += new Vector3(
                        holder.transform.position.x - fb.center.x,
                        holder.transform.position.y - fb.min.y,
                        holder.transform.position.z - fb.center.z);

                    if (addColliders && TryComputeExactBounds(inst, out Bounds cb))
                    {
                        Vector3 localC = holder.transform.InverseTransformPoint(cb.center);
                        Vector3 localMin = holder.transform.InverseTransformPoint(cb.min);
                        float trimY = Mathf.Max(2.5f, cb.size.y * 0.88f);
                        BoxCollider bc = holder.AddComponent<BoxCollider>();
                        bc.center = new Vector3(localC.x, localMin.y + trimY * 0.5f, localC.z);
                        bc.size = new Vector3(cb.size.x * 0.86f, trimY, cb.size.z * 0.86f);
                    }
                }
            }

            holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Uzoq osmono'par binolar 60 FPS uchun soyasiz + GPU Instancing rejimida ishlaydi:
            bool castShadows = addColliders;
            Renderer[] rends = holder.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rends.Length; r++)
            {
                Renderer rend = rends[r];
                if (rend == null) continue;
                rend.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                rend.receiveShadows = castShadows;
                rend.lightProbeUsage = LightProbeUsage.Off;
                rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
                rend.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                Material[] mats = rend.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null && !mats[m].enableInstancing) mats[m].enableInstancing = true;
                }
            }
        }

        return skyRoot.gameObject;
    }

    private static uint HashUInt(uint x)
    {
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return x;
    }

    public static Material GetOrCreateSunsetSkyboxMaterial()
    {
        if (cachedSunsetSkyboxMat != null) return cachedSunsetSkyboxMat;
        Texture2D sunsetTex = Resources.Load<Texture2D>("CitySky/belfast_sunset_puresky");
        Shader panoShader = Shader.Find("Skybox/Panoramic");
        if (sunsetTex == null || panoShader == null) return null;

        Material panoSky = new Material(panoShader);
        panoSky.name = "Game_GoldenTwilightSkybox";
        panoSky.SetTexture("_MainTex", sunsetTex);
        if (panoSky.HasProperty("_Exposure")) panoSky.SetFloat("_Exposure", 1.16f);
        if (panoSky.HasProperty("_Rotation")) panoSky.SetFloat("_Rotation", 42f);
        if (panoSky.HasProperty("_Mapping")) panoSky.SetFloat("_Mapping", 1f);
        if (panoSky.HasProperty("_ImageType")) panoSky.SetFloat("_ImageType", 0f);
        cachedSunsetSkyboxMat = panoSky;
        return cachedSunsetSkyboxMat;
    }

    public static void ApplyTronAtmosphereAndLighting(Camera cam)
    {
        Material sunsetSky = GetOrCreateSunsetSkyboxMaterial();
        bool hasSunsetSky = sunsetSky != null;
        if (hasSunsetSky)
        {
            RenderSettings.skybox = sunsetSky;
        }
        else
        {
            Material skyMat = CreateTronSkyboxMaterial();
            if (skyMat != null) RenderSettings.skybox = skyMat;
        }

        // Tabiiy, tiniq va neytral kunduzgi/kechki yoritish (sariq filtrsiz, 2K yumshoq soyalar bilan):
        RenderSettings.ambientMode = AmbientMode.Trilight;
        if (hasSunsetSky)
        {
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.58f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.57f, 0.59f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.31f, 0.32f);
            RenderSettings.ambientIntensity = 1.05f;
        }
        else
        {
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.58f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.57f, 0.59f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.31f, 0.32f);
            RenderSettings.ambientIntensity = 1.05f;
        }
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 0.95f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.64f, 0.69f, 0.76f);
        RenderSettings.fogDensity = 0.00180f;

        Light dirLight = null;
        Light[] lights = Object.FindObjectsByType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                dirLight = lights[i];
                break;
            }
        }
        if (dirLight == null)
        {
            GameObject dlObj = new GameObject("City_Sunlight");
            dirLight = dlObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
        }
        dirLight.color = new Color(1.0f, 0.98f, 0.95f);
        dirLight.intensity = 2.35f;
        dirLight.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
        dirLight.shadowStrength = 0.62f;
        dirLight.shadows = LightShadows.Soft;
        dirLight.shadowBias = 0.035f;
        dirLight.shadowNormalBias = 0.32f;
        RenderSettings.sun = dirLight;
        DynamicGI.UpdateEnvironment();
        CinematicAtmosphereController.ReapplyCurrentMode();

        if (cam != null)
        {
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = RenderSettings.fogColor;
            if (cam.farClipPlane > 420f) cam.farClipPlane = 420f;
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            // Hardware 2x MSAA yoqilgani uchun qo'shaloq SMAA ni o'chiramiz (FPS sezilarli oshadi):
            camData.antialiasing = AntialiasingMode.None;
        }

        if (GameObject.Find("Tron_PostProcessVolume") == null)
        {
            GameObject volObj = new GameObject("Tron_PostProcessVolume");
            Volume volume = volObj.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5f;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.60f);
            bloom.highQualityFiltering.Override(false);
            bloom.tint.Override(Color.white);

            Tonemapping tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.14f);
            vignette.smoothness.Override(0.50f);
            vignette.color.Override(new Color(0.03f, 0.04f, 0.06f));

            ColorAdjustments colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.08f);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(6f);

            WhiteBalance wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(0f);
            wb.tint.Override(0f);

            volume.sharedProfile = profile;
        }
    }

    private static float SampleSmoothNoise2D(float x, float y, int seed)
    {
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float tx = x - x0;
        float ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);

        float v00 = (HashUInt((uint)(x0 * 1973 + y0 * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;
        float v10 = (HashUInt((uint)((x0 + 1) * 1973 + y0 * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;
        float v01 = (HashUInt((uint)(x0 * 1973 + (y0 + 1) * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;
        float v11 = (HashUInt((uint)((x0 + 1) * 1973 + (y0 + 1) * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;

        float nx0 = Mathf.Lerp(v00, v10, tx);
        float nx1 = Mathf.Lerp(v01, v11, tx);
        return Mathf.Lerp(nx0, nx1, ty);
    }

    private static float SamplePeriodicNoise2D(float u, float v, int period, int seed)
    {
        float x = u * period;
        float y = v * period;
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float tx = x - x0;
        float ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);

        int ix0 = ((x0 % period) + period) % period;
        int iy0 = ((y0 % period) + period) % period;
        int ix1 = (ix0 + 1) % period;
        int iy1 = (iy0 + 1) % period;

        float v00 = (HashUInt((uint)(ix0 * 1973 + iy0 * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;
        float v10 = (HashUInt((uint)(ix1 * 1973 + iy0 * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;
        float v01 = (HashUInt((uint)(ix0 * 1973 + iy1 * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;
        float v11 = (HashUInt((uint)(ix1 * 1973 + iy1 * 9277 + seed * 4999)) & 0xFFFFu) / 65535f;

        float nx0 = Mathf.Lerp(v00, v10, tx);
        float nx1 = Mathf.Lerp(v01, v11, tx);
        return Mathf.Lerp(nx0, nx1, ty);
    }

    private static float SampleFbm2D(float x, float y, int seed)
    {
        float sum = 0f;
        float amp = 0.52f;
        float freq = 1f;
        for (int o = 0; o < 4; o++)
        {
            sum += amp * SampleSmoothNoise2D(x * freq, y * freq, seed + o * 31);
            freq *= 2.05f;
            amp *= 0.48f;
        }
        return Mathf.Clamp01(sum);
    }

    public static Texture2D CreateWetPuddleMaskTexture()
    {
        if (cachedWetPuddleMask != null) return cachedWetPuddleMask;

        const int size = 512;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        tex.name = "MetroWetPuddle_Mask";
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 8;

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float n = SamplePeriodicNoise2D(u, v, 4, 211) * 0.56f
                        + SamplePeriodicNoise2D(u, v, 8, 503) * 0.30f
                        + SamplePeriodicNoise2D(u, v, 16, 887) * 0.14f;
                float puddle = Mathf.SmoothStep(0.50f, 0.68f, n);
                float smooth = Mathf.Lerp(0.18f, 0.94f, puddle);
                byte smByte = (byte)Mathf.RoundToInt(smooth * 255f);
                pixels[y * size + x] = new Color32(6, 6, 6, smByte);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        cachedWetPuddleMask = tex;
        return tex;
    }

    public static Texture2D CreateHazardStripeTexture(out Texture2D normalTex)
    {
        if (cachedHazardAlbedo != null && cachedHazardNormal != null)
        {
            normalTex = cachedHazardNormal;
            return cachedHazardAlbedo;
        }

        const int size = 256;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
        albedo.name = "HazardStripe_Albedo";
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;

        Color32[] aPixels = new Color32[size * size];
        float[] heights = new float[size * size];
        Color yellow = new Color(0.84f, 0.64f, 0.14f);
        Color charcoal = new Color(0.12f, 0.13f, 0.14f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;
                float diag = ((u + v) * 4f) % 1f;
                float stripe = Mathf.SmoothStep(0.45f, 0.49f, diag) - Mathf.SmoothStep(0.95f, 0.99f, diag);
                float chip = SamplePeriodicNoise2D(u, v, 16, 331) * 0.35f + SamplePeriodicNoise2D(u, v, 32, 719) * 0.25f;
                float grain = (((HashUInt((uint)(x * 9187 + y * 5381)) & 0xFFu) / 255f) - 0.5f) * 0.08f;

                Color c = Color.Lerp(charcoal, yellow, Mathf.Clamp01(stripe));
                if (chip > 0.44f) c = Color.Lerp(c, new Color(0.32f, 0.33f, 0.34f), (chip - 0.44f) * 2.4f);
                c.r = Mathf.Clamp01(c.r + grain);
                c.g = Mathf.Clamp01(c.g + grain);
                c.b = Mathf.Clamp01(c.b + grain);
                c.a = 1f;

                int idx = y * size + x;
                aPixels[idx] = c;
                heights[idx] = 0.52f + grain * 1.5f - (chip > 0.44f ? 0.18f : 0f);
            }
        }

        albedo.SetPixels32(aPixels);
        albedo.Apply(true, true);
        cachedHazardAlbedo = albedo;
        cachedHazardNormal = BuildNormalFromHeight(heights, size, 2.4f, "HazardStripe_Normal");
        normalTex = cachedHazardNormal;
        return albedo;
    }

    private static Shader GetDefaultLitShader()
    {
        return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
    }

    public static Material CreateArenaYardMaterial(Vector2 tiling)
    {
        if (cachedLoadedYardTex == null) cachedLoadedYardTex = Resources.Load<Texture2D>("CityTextures/arena_concrete_yard") ?? Resources.Load<Texture2D>("CityTextures/concrete_diff");
        if (cachedLoadedConcreteNorTex == null) cachedLoadedConcreteNorTex = Resources.Load<Texture2D>("CityTextures/concrete_nor");
        if (cachedLoadedYardNorTex == null) cachedLoadedYardNorTex = Resources.Load<Texture2D>("CityTextures/arena_yard_nor") ?? cachedLoadedConcreteNorTex;
        return BuildExternalPbrMaterial("ArenaConcreteYard_Mat", cachedLoadedYardTex, cachedLoadedYardNorTex, null, new Color(0.92f, 0.90f, 0.86f), 0.04f, 0.26f, 0.92f, tiling);
    }

    public static Material CreateWeatheredConcreteWallMaterial(Vector2 tiling, Color tint)
    {
        if (cachedLoadedWallTex == null) cachedLoadedWallTex = Resources.Load<Texture2D>("CityTextures/arena_concrete_wall") ?? Resources.Load<Texture2D>("CityTextures/concrete_diff");
        if (cachedLoadedConcreteNorTex == null) cachedLoadedConcreteNorTex = Resources.Load<Texture2D>("CityTextures/concrete_nor");
        if (cachedLoadedWallNorTex == null) cachedLoadedWallNorTex = Resources.Load<Texture2D>("CityTextures/arena_wall_nor") ?? cachedLoadedConcreteNorTex;
        return BuildExternalPbrMaterial("WeatheredConcreteWall_Mat", cachedLoadedWallTex, cachedLoadedWallNorTex, null, tint, 0.05f, 0.20f, 0.95f, tiling);
    }

    public static Material CreateMetroWetFloorMaterial(Vector2 tiling)
    {
        if (cachedLoadedMetroFloorTex == null) cachedLoadedMetroFloorTex = Resources.Load<Texture2D>("CityTextures/metro_wet_floor") ?? Resources.Load<Texture2D>("CityTextures/concrete_diff");
        if (cachedLoadedConcreteNorTex == null) cachedLoadedConcreteNorTex = Resources.Load<Texture2D>("CityTextures/concrete_nor");
        if (cachedLoadedMetroFloorNorTex == null) cachedLoadedMetroFloorNorTex = Resources.Load<Texture2D>("CityTextures/metro_floor_nor") ?? cachedLoadedConcreteNorTex;
        Texture2D puddleMask = CreateWetPuddleMaskTexture();
        return BuildExternalPbrMaterial("MetroWetFloor_Mat", cachedLoadedMetroFloorTex, cachedLoadedMetroFloorNorTex, puddleMask, new Color(0.95f, 0.96f, 0.98f), 1.0f, 0.95f, 0.82f, tiling);
    }

    public static Material CreateMetroTiledPillarMaterial(Vector2 tiling)
    {
        if (cachedLoadedMetroPillarTex == null) cachedLoadedMetroPillarTex = Resources.Load<Texture2D>("CityTextures/metro_tiled_pillar") ?? Resources.Load<Texture2D>("CityTextures/wall_diff");
        if (cachedLoadedConcreteNorTex == null) cachedLoadedConcreteNorTex = Resources.Load<Texture2D>("CityTextures/concrete_nor");
        if (cachedLoadedMetroPillarNorTex == null) cachedLoadedMetroPillarNorTex = Resources.Load<Texture2D>("CityTextures/metro_pillar_nor") ?? cachedLoadedConcreteNorTex;
        return BuildExternalPbrMaterial("MetroTiledPillar_Mat", cachedLoadedMetroPillarTex, cachedLoadedMetroPillarNorTex, null, new Color(0.76f, 0.77f, 0.76f), 0.08f, 0.32f, 0.92f, tiling);
    }

    public static Material CreateHazardConcreteMaterial(Vector2 tiling)
    {
        Texture2D alb = CreateHazardStripeTexture(out Texture2D nor);
        return BuildExternalPbrMaterial("HazardConcrete_Mat", alb, nor, null, Color.white, 0.06f, 0.28f, 0.70f, tiling);
    }

    private static Material BuildExternalPbrMaterial(
        string matName,
        Texture2D albedoTex,
        Texture2D normalTex,
        Texture2D metallicGlossTex,
        Color tint,
        float metallic,
        float smoothness,
        float bumpScale,
        Vector2 tiling)
    {
        Material mat = new Material(GetDefaultLitShader());
        mat.name = matName;
        mat.enableInstancing = true;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (albedoTex != null)
        {
            if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", albedoTex); mat.SetTextureScale("_BaseMap", tiling); }
            if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", albedoTex); mat.SetTextureScale("_MainTex", tiling); }
        }
        ApplyPbrMaps(mat, normalTex, metallicGlossTex, tiling, bumpScale);
        return mat;
    }

    public static ReflectionProbe CreateZoneReflectionProbe(string name, Transform parent, Vector3 pos, Vector3 boxSize)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;

        ReflectionProbe probe = obj.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
        probe.boxProjection = true;
        probe.resolution = 64;
        probe.intensity = 0.85f;
        probe.size = boxSize;
        probe.enabled = false;
        return probe;
    }

    public static void DecorateTronArena(
        Transform parent,
        Material floorMat,
        Material obsidianMat,
        Material cyanNeonMat,
        Material orangeNeonMat,
        Material whiteCyanMat)
    {
        if (parent == null) return;

        // Sahnada qolib ketgan oq "graund" tekisligi bo'lsa, TRON qora-neon uslubiga moslaymiz:
        GameObject strayGround = GameObject.Find("graund");
        if (strayGround != null && floorMat != null)
        {
            Renderer strayRend = strayGround.GetComponent<Renderer>();
            if (strayRend != null)
            {
                Material localFloor = new Material(floorMat);
                if (localFloor.HasProperty("_BaseMap")) localFloor.SetTextureScale("_BaseMap", new Vector2(2.5f, 2.5f));
                if (localFloor.HasProperty("_MainTex")) localFloor.SetTextureScale("_MainTex", new Vector2(2.5f, 2.5f));
                if (localFloor.HasProperty("_EmissionMap")) localFloor.SetTextureScale("_EmissionMap", new Vector2(2.5f, 2.5f));
                strayRend.sharedMaterial = localFloor;
            }
        }

        // 1. Kengaytirilgan baza beton yo'l chiziqlari (148x164m):
        Transform runwayRoot = new GameObject("Military_CompoundYard").transform;
        runwayRoot.SetParent(parent, false);
        List<GameObject> runwayBatch = new List<GameObject>(28);
        for (float z = -66f; z <= 64f; z += 6.5f)
        {
            runwayBatch.Add(CreateDecorBox("CenterRoadDash", runwayRoot, new Vector3(0f, 0.014f, z), new Vector3(0.16f, 0.014f, 2.8f), orangeNeonMat, Quaternion.identity, false));
        }
        CombineStaticBatchSafely(runwayBatch, runwayRoot.gameObject);

        // 2. Kengaytirilgan tashqi devorlarning temir-beton tayanch ustunlari (X=+-92m, Z=+-102m):
        Transform perimeterRoot = new GameObject("Military_PerimeterFrames").transform;
        perimeterRoot.SetParent(parent, false);
        List<GameObject> perimBatch = new List<GameObject>(112);

        for (float pos = -75f; pos <= 75f; pos += 15f)
        {
            if (Mathf.Abs(pos) < 1f) continue;
            perimBatch.Add(CreateDecorBox("Rib_N", perimeterRoot, new Vector3(pos, 3.8f, 101.36f), new Vector3(0.85f, 7.6f, 0.50f), obsidianMat));
            perimBatch.Add(CreateDecorBox("Rib_S", perimeterRoot, new Vector3(pos, 3.8f, -101.36f), new Vector3(0.85f, 7.6f, 0.50f), obsidianMat));
        }
        for (float pos = -85f; pos <= 85f; pos += 17f)
        {
            if (Mathf.Abs(pos) < 1f) continue;
            perimBatch.Add(CreateDecorBox("Rib_E", perimeterRoot, new Vector3(91.36f, 3.8f, pos), new Vector3(0.50f, 7.6f, 0.85f), obsidianMat));
            perimBatch.Add(CreateDecorBox("Rib_W", perimeterRoot, new Vector3(-91.36f, 3.8f, pos), new Vector3(0.50f, 7.6f, 0.85f), obsidianMat));
        }

        // 3. 4 ta burchak po'lat projektor minoralari:
        BuildCornerPylon(perimeterRoot, "Watchtower_NE", 90.4f, 100.4f, obsidianMat, whiteCyanMat, perimBatch);
        BuildCornerPylon(perimeterRoot, "Watchtower_NW", -90.4f, 100.4f, obsidianMat, whiteCyanMat, perimBatch);
        BuildCornerPylon(perimeterRoot, "Watchtower_SE", 90.4f, -100.4f, obsidianMat, whiteCyanMat, perimBatch);
        BuildCornerPylon(perimeterRoot, "Watchtower_SW", -90.4f, -100.4f, obsidianMat, whiteCyanMat, perimBatch);

        // 4. 3 ta keng sanoat angar po'lat fermasi:
        float[] archZ = { -32f, 12f, 52f };
        for (int i = 0; i < archZ.Length; i++)
        {
            BuildOverheadArch(perimeterRoot, "HangarTruss_" + i, archZ[i], obsidianMat, cyanNeonMat, whiteCyanMat, perimBatch);
        }

        // 5. Markaziy ko'prik rampa po'lat panjaralari:
        BuildOverpassNeonDetails(perimeterRoot, cyanNeonMat, cyanNeonMat, perimBatch);
        CombineStaticBatchSafely(perimBatch, perimeterRoot.gameObject);

        // 6. 4 ta taktik xonaga oppoq ship chiroqlari va ichki yoritgichlar:
        DecorateRoom(parent, "Room_West", new Vector3(-48f, 0f, 8f), new Vector3(10.0f, 3.6f, 9.0f), whiteCyanMat, new Color(0.98f, 0.99f, 1.0f));
        DecorateRoom(parent, "Room_East", new Vector3(48f, 0f, 8f), new Vector3(10.0f, 3.6f, 9.0f), whiteCyanMat, new Color(0.98f, 0.99f, 1.0f));
        DecorateRoom(parent, "Room_North", new Vector3(0f, 0f, 69f), new Vector3(12.0f, 3.6f, 8.0f), whiteCyanMat, new Color(0.98f, 0.99f, 1.0f));
        DecorateRoom(parent, "Room_NorthEast", new Vector3(46f, 0f, 54f), new Vector3(10.0f, 3.6f, 8.6f), whiteCyanMat, new Color(0.98f, 0.99f, 1.0f));

        // 7. Tashqarida 100% HAQIQIY 3D zamonaviy osmono'par shahar halqasi (kod quti-binolarsiz!):
        BuildDistantSkylineAndPortal(parent, obsidianMat, cyanNeonMat, orangeNeonMat, whiteCyanMat);

        // 8. Arenadagi asosiy soyali hududlar uchun maqsadli to'ldiruvchi chiroqlar:
        Transform lightsRoot = new GameObject("City_ArenaLights").transform;
        lightsRoot.SetParent(parent, false);
        CreatePointLight("ArenaFill_Overpass", lightsRoot, new Vector3(0f, 4.6f, 18f), new Color(0.98f, 0.99f, 1.0f), 22f, 12f);
        CreatePointLight("ArenaFill_Tunnel", lightsRoot, new Vector3(-20f, 3.2f, -36f), new Color(0.98f, 0.99f, 1.0f), 16f, 12f);

        CreateZoneReflectionProbe("Arena_ReflectionProbe", parent, new Vector3(0f, 3.2f, 0f), new Vector3(150f, 14f, 166f));
    }

    private static void BuildCornerPylon(Transform parent, string name, float x, float z, Material obsidianMat, Material lampMat, List<GameObject> batch)
    {
        Transform pRoot = new GameObject(name).transform;
        pRoot.SetParent(parent, false);
        pRoot.localPosition = new Vector3(x, 0f, z);

        batch.Add(CreateDecorBox("Shaft", pRoot, new Vector3(0f, 13.5f, 0f), new Vector3(2.0f, 14.0f, 2.0f), obsidianMat));
        batch.Add(CreateDecorBox("Cap", pRoot, new Vector3(0f, 20.6f, 0f), new Vector3(3.1f, 0.65f, 3.1f), obsidianMat));

        float sx = x > 0f ? -1.4f : 1.4f;
        float sz = z > 0f ? -1.4f : 1.4f;
        batch.Add(CreateDecorBox("FloodLamp", pRoot, new Vector3(sx, 20.1f, sz), new Vector3(0.55f, 0.35f, 0.55f), lampMat, Quaternion.identity, false));
    }

    private static void BuildOverheadArch(Transform parent, string name, float zPos, Material obsidianMat, Material steelMat, Material lampMat, List<GameObject> batch)
    {
        Transform aRoot = new GameObject(name).transform;
        aRoot.SetParent(parent, false);
        aRoot.localPosition = new Vector3(0f, 0f, zPos);

        batch.Add(CreateDecorBox("Leg_L", aRoot, new Vector3(-37.5f, 8.6f, 0f), new Vector3(1.3f, 17.2f, 1.5f), obsidianMat));
        batch.Add(CreateDecorBox("Leg_R", aRoot, new Vector3(37.5f, 8.6f, 0f), new Vector3(1.3f, 17.2f, 1.5f), obsidianMat));
        batch.Add(CreateDecorBox("Span", aRoot, new Vector3(0f, 17.2f, 0f), new Vector3(76.4f, 1.25f, 1.5f), steelMat));
        batch.Add(CreateDecorBox("Span_LampL", aRoot, new Vector3(-18f, 16.52f, 0f), new Vector3(2.2f, 0.12f, 0.48f), lampMat, Quaternion.identity, false));
        batch.Add(CreateDecorBox("Span_LampR", aRoot, new Vector3(18f, 16.52f, 0f), new Vector3(2.2f, 0.12f, 0.48f), lampMat, Quaternion.identity, false));
    }

    private static void BuildOverpassNeonDetails(Transform parent, Material steelMat, Material unusedMat, List<GameObject> batch)
    {
        Quaternion rotL = Quaternion.Euler(0f, 0f, 16.7f);
        Quaternion rotR = Quaternion.Euler(0f, 0f, -16.7f);
        batch.Add(CreateDecorBox("RampL_RailFront", parent, new Vector3(-12.96f, 1.24f, 15.6f), new Vector3(8.6f, 0.08f, 0.08f), steelMat, rotL, false));
        batch.Add(CreateDecorBox("RampL_RailBack", parent, new Vector3(-12.96f, 1.24f, 20.4f), new Vector3(8.6f, 0.08f, 0.08f), steelMat, rotL, false));
        batch.Add(CreateDecorBox("RampR_RailFront", parent, new Vector3(12.96f, 1.24f, 15.6f), new Vector3(8.6f, 0.08f, 0.08f), steelMat, rotR, false));
        batch.Add(CreateDecorBox("RampR_RailBack", parent, new Vector3(12.96f, 1.24f, 20.4f), new Vector3(8.6f, 0.08f, 0.08f), steelMat, rotR, false));
    }

    private static void DecorateRoom(Transform parent, string name, Vector3 center, Vector3 size, Material lampMat, Color lightColor)
    {
        Transform rRoot = new GameObject("Military_" + name + "_Lights").transform;
        rRoot.SetParent(parent, false);
        rRoot.localPosition = center;

        // Xona ichki oppoq ship yoritgichi:
        CreateDecorBox("CeilingPanel", rRoot, new Vector3(0f, size.y - 0.04f, 0f), new Vector3(size.x * 0.65f, 0.08f, 1.10f), lampMat, Quaternion.identity, false);
        CreatePointLight("InteriorLight", rRoot, new Vector3(0f, size.y - 0.45f, 0f), lightColor, 12.5f, 18f);
    }

    private static void BuildDistantSkylineAndPortal(
        Transform parent,
        Material obsidianMat,
        Material cyanMat,
        Material orangeMat,
        Material portalMat)
    {
        // Kengaytirilgan 184x204m Arena tashqarisidagi 24 ta HAQIQIY 3D zamonaviy osmono'par bino:
        Vector4[] towers =
        {
            new Vector4(-54f, 134f, 18f, 104f),
            new Vector4(  0f, 142f, 21f, 136f),
            new Vector4( 54f, 134f, 19f, 114f),
            new Vector4(-108f, 144f, 22f, 142f),
            new Vector4( 108f, 144f, 22f, 146f),
            new Vector4(-28f, 178f, 24f, 154f),
            new Vector4( 32f, 180f, 24f, 158f),

            new Vector4(-128f,  68f, 20f, 124f),
            new Vector4(-130f,  10f, 19f, 108f),
            new Vector4(-128f, -52f, 20f, 120f),
            new Vector4(-138f, -112f, 22f, 134f),
            new Vector4(-168f,  30f, 24f, 148f),
            new Vector4(-168f, -38f, 22f, 138f),

            new Vector4( 128f,  68f, 20f, 126f),
            new Vector4( 130f,  10f, 19f, 112f),
            new Vector4( 128f, -52f, 20f, 122f),
            new Vector4( 138f, -112f, 22f, 136f),
            new Vector4( 168f,  30f, 24f, 152f),
            new Vector4( 168f, -38f, 22f, 140f),

            new Vector4(-62f, -138f, 19f, 110f),
            new Vector4(  0f, -146f, 22f, 138f),
            new Vector4( 62f, -138f, 19f, 114f),
            new Vector4(-112f, -162f, 23f, 144f),
            new Vector4( 112f, -162f, 23f, 146f)
        };

        BuildSkyscraperRing(parent, towers, obsidianMat, -2f, false);
    }

    private static GameObject CreateDecorBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        return CreateDecorBox(name, parent, pos, scale, mat, Quaternion.identity, true);
    }

    private static GameObject CreateDecorBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion rot, bool castShadows = true)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.isStatic = true;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;
        obj.transform.localScale = scale;

        Collider col = obj.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null)
        {
            if (mat != null) r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
        }
        return obj;
    }

    private static void CreatePointLight(string name, Transform parent, Vector3 pos, Color color, float range, float intensity)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;

        Light l = obj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    public static bool TryComputeExactBounds(GameObject root, out Bounds bounds)
    {
        bounds = new Bounds(root != null ? root.transform.position : Vector3.zero, Vector3.zero);
        if (root == null) return false;

        bool hasAny = false;
        MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            EncapsulateTransformedBounds(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref bounds, ref hasAny);
        }
        if (hasAny && bounds.size.magnitude > 0.01f) return true;

        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] == null) continue;
            if (!hasAny) { bounds = rs[i].bounds; hasAny = true; }
            else bounds.Encapsulate(rs[i].bounds);
        }
        return hasAny && bounds.size.magnitude > 0.01f;
    }

    public static void EncapsulateTransformedBounds(Bounds localBounds, Matrix4x4 localToWorld, ref Bounds target, ref bool hasAny)
    {
        Vector3 c = localBounds.center;
        Vector3 e = localBounds.extents;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 wp = localToWorld.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                    if (!hasAny) { target = new Bounds(wp, Vector3.zero); hasAny = true; }
                    else target.Encapsulate(wp);
                }
            }
        }
    }
}

/// <summary>
/// Zero-GC TRON muhiti pulsatsiya va devor relsi bo'ylab yuguruvchi yorug'lik nurlari.
/// </summary>
public class TronAmbientPulse : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Material portalMat;
    private Color basePortalEmission;
    private Transform pulseNorth;
    private Transform pulseSouth;
    private Vector3 northBasePos;
    private Vector3 southBasePos;
    private float elapsed;

    public void Initialize(Material portalMaterial, Transform northPulse, Transform southPulse)
    {
        portalMat = portalMaterial;
        if (portalMat != null && portalMat.HasProperty(EmissionColorId))
        {
            basePortalEmission = portalMat.GetColor(EmissionColorId);
        }
        pulseNorth = northPulse;
        pulseSouth = southPulse;
        if (pulseNorth != null) northBasePos = pulseNorth.localPosition;
        if (pulseSouth != null) southBasePos = pulseSouth.localPosition;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        elapsed += dt;

        if (portalMat != null)
        {
            float pulse = 0.85f + 0.25f * Mathf.Sin(elapsed * 2.1f);
            portalMat.SetColor(EmissionColorId, basePortalEmission * pulse);
        }

        if (pulseNorth != null)
        {
            float x = Mathf.Sin(elapsed * 0.55f) * 38f;
            pulseNorth.localPosition = new Vector3(x, northBasePos.y, northBasePos.z);
        }

        if (pulseSouth != null)
        {
            float x = -Mathf.Sin(elapsed * 0.45f) * 38f;
            pulseSouth.localPosition = new Vector3(x, southBasePos.y, southBasePos.z);
        }
    }

    void OnDestroy()
    {
        if (portalMat != null)
        {
            Destroy(portalMat);
        }
    }
}
