using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Shared helper for loading realistic CC0 GLB/glTF Resources prefabs,
/// stripping stray embedded non-visual components, aligning orientation/bounds,
/// and grounding visuals accurately without rotated-AABB distortion or wiping
/// glTFast root node transforms.
/// </summary>
public static class RealisticPropHelper
{
    public static GameObject LoadFirstAvailable(params string[] resourcePaths)
    {
        if (resourcePaths == null) return null;
        for (int i = 0; i < resourcePaths.Length; i++)
        {
            string p = resourcePaths[i];
            if (string.IsNullOrEmpty(p)) continue;
            GameObject prefab = Resources.Load<GameObject>(p);
            if (prefab != null) return prefab;
        }
        return null;
    }

    private static void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Object.Destroy(obj);
        else Object.DestroyImmediate(obj);
    }

    public static void StripNonVisualComponents(GameObject root, bool removeColliders = true)
    {
        if (root == null) return;
        if (removeColliders)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            {
                if (c != null) SafeDestroy(c);
            }
        }
        foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
        {
            if (c != null) { c.enabled = false; SafeDestroy(c); }
        }
        foreach (AudioListener a in root.GetComponentsInChildren<AudioListener>(true))
        {
            if (a != null) { a.enabled = false; SafeDestroy(a); }
        }
        foreach (Light l in root.GetComponentsInChildren<Light>(true))
        {
            if (l != null) { l.enabled = false; SafeDestroy(l); }
        }
        foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
        {
            if (rb != null) SafeDestroy(rb);
        }
    }

    public static void SetShadowCasting(GameObject root, ShadowCastingMode mode)
    {
        if (root == null) return;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r != null) r.shadowCastingMode = mode;
        }
    }

    public static float GetRealisticVehicleLength(GameObject prefab, float defaultLength = 5.4f)
    {
        if (prefab == null || string.IsNullOrEmpty(prefab.name)) return defaultLength;
        string n = prefab.name.ToLowerInvariant();
        if (n.Contains("bus")) return 11.4f;
        if (n.Contains("fuel-tanker") || n.Contains("fire-tanker") || n.Contains("red-fire-truck")) return 8.8f;
        if (n.Contains("tank")) return 8.6f;
        if (n.Contains("personnel-carrier") || n.Contains("apc")) return 8.4f;
        if (n.Contains("ural") || n.Contains("army-cargo-truck") || n.Contains("swat-armored-truck")) return 8.2f;
        if (n.Contains("armored-security-van") || n.Contains("ambulance")) return 6.4f;
        if (n.Contains("military-utility-4x4") || n.Contains("overland-4x4") || n.Contains("suv")) return 5.8f;
        if (n.Contains("motorcycle")) return 2.35f;
        return defaultLength;
    }

    public static void OptimizePropRendering(GameObject root, Bounds worldBounds, bool isWorldProp, bool forceCastShadows = false)
    {
        if (root == null) return;
        float maxDim = Mathf.Max(worldBounds.size.x, Mathf.Max(worldBounds.size.y, worldBounds.size.z));
        float height = worldBounds.size.y;
        bool castShadows = forceCastShadows || maxDim >= 5.5f || height >= 4.2f;

        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            Material[] mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] != null) mats[m].enableInstancing = true;
            }
        }

        if (isWorldProp && rends.Length > 0)
        {
            LODGroup lod = root.GetComponent<LODGroup>();
            if (lod == null) lod = root.AddComponent<LODGroup>();
            float cullThreshold = maxDim < 2.2f ? 0.055f : (maxDim < 5.0f ? 0.032f : 0.016f);
            lod.SetLODs(new[] { new LOD(cullThreshold, rends) });
            lod.RecalculateBounds();
        }
    }

    public static GameObject SpawnFittedVehicleByLength(
        Transform parent,
        string name,
        GameObject prefab,
        float targetLengthMeters,
        Vector3 position,
        float yawDeg,
        bool worldSpace = true,
        bool addBoxCollider = true,
        float maxColliderHeight = 3.4f)
    {
        if (prefab == null) return null;

        GameObject holder = new GameObject(name);
        holder.transform.position = Vector3.zero;
        holder.transform.rotation = Quaternion.identity;
        holder.transform.localScale = Vector3.one;

        GameObject align = new GameObject(name + "_Pivot");
        align.transform.SetParent(holder.transform, false);
        align.transform.localPosition = Vector3.zero;
        align.transform.localRotation = Quaternion.identity;
        align.transform.localScale = Vector3.one;

        // Preserve prefab's imported glTFast root localRotation and localScale!
        GameObject inst = Object.Instantiate(prefab, align.transform);
        inst.transform.localPosition = Vector3.zero;
        StripNonVisualComponents(inst, removeColliders: true);

        Quaternion uprightRot = ComputeBestHorizontalUprightRotation(inst, align.transform, true);
        align.transform.localRotation = uprightRot;

        Bounds finalBounds = default;
        bool hasBounds = false;
        if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds b))
        {
            if (b.size.x > b.size.z * 1.05f)
            {
                align.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * uprightRot;
                TronEnvironmentBuilder.TryComputeExactBounds(inst, out b);
            }

            float s = Mathf.Max(0.01f, targetLengthMeters / Mathf.Max(0.05f, b.size.z));
            align.transform.localScale = Vector3.one * s;

            if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds fb))
            {
                align.transform.localPosition = new Vector3(-fb.center.x, -fb.min.y, -fb.center.z);
                finalBounds = fb;
                hasBounds = true;

                if (addBoxCollider && TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds cb))
                {
                    // Mashina usti/kapoti va yon oynalari yonidan otganda ko'rinmas devorga tegmasligi uchun zich kolider:
                    float colH = Mathf.Clamp(cb.size.y, 0.95f, maxColliderHeight);
                    float lowerH = colH * 0.45f;
                    BoxCollider lowerBc = holder.AddComponent<BoxCollider>();
                    lowerBc.center = new Vector3(cb.center.x, lowerH * 0.5f, cb.center.z);
                    lowerBc.size = new Vector3(
                        Mathf.Max(0.50f, cb.size.x * 0.76f),
                        lowerH,
                        Mathf.Max(0.90f, cb.size.z * 0.82f));

                    float upperH = colH * 0.30f;
                    BoxCollider cabinBc = holder.AddComponent<BoxCollider>();
                    cabinBc.center = new Vector3(cb.center.x, lowerH + upperH * 0.44f, cb.center.z);
                    cabinBc.size = new Vector3(
                        Mathf.Max(0.42f, cb.size.x * 0.62f),
                        upperH,
                        Mathf.Max(0.60f, cb.size.z * 0.42f));
                    finalBounds = cb;
                }
            }
        }

        holder.transform.SetParent(parent, false);
        if (worldSpace)
        {
            holder.transform.position = position;
            holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        }
        else
        {
            holder.transform.localPosition = position;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        }

        if (hasBounds)
        {
            OptimizePropRendering(holder, finalBounds, isWorldProp: true, forceCastShadows: true);
        }

        return holder;
    }

    /// <summary>
    /// Ensures vehicles, forklifts, and horizontal equipment stand upright on wheels/base
    /// instead of nose-down or inverted, preserving prefab's own root node transform.
    /// </summary>
    public static Quaternion ComputeBestHorizontalUprightRotation(GameObject inst, Transform alignTransform, bool forceCheckVerticalAspect)
    {
        if (inst == null || alignTransform == null) return Quaternion.identity;

        Quaternion prevRot = alignTransform.localRotation;
        alignTransform.localRotation = Quaternion.identity;
        if (!TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds idBounds))
        {
            alignTransform.localRotation = prevRot;
            return Quaternion.identity;
        }

        bool hasWheels = TryGetMatchingBounds(inst.transform, out Bounds idWheels, "wheel", "tire", "rim", "axle", "koles", "shina");
        bool wheelsMisplaced = hasWheels && (idWheels.center.y >= idBounds.center.y - 0.04f || idWheels.size.y >= Mathf.Max(idWheels.size.x, idWheels.size.z) * 0.95f);
        bool standingOnEnd = forceCheckVerticalAspect && idBounds.size.y > Mathf.Max(idBounds.size.x, idBounds.size.z) * 1.15f;

        if (!wheelsMisplaced && !standingOnEnd)
        {
            alignTransform.localRotation = prevRot;
            return Quaternion.identity;
        }

        Quaternion[] candidates =
        {
            Quaternion.identity,
            Quaternion.Euler(-90f, 0f, 0f),
            Quaternion.Euler(90f, 0f, 0f),
            Quaternion.Euler(0f, 0f, 90f),
            Quaternion.Euler(0f, 0f, -90f),
            Quaternion.Euler(180f, 0f, 0f)
        };

        Quaternion bestRot = Quaternion.identity;
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < candidates.Length; i++)
        {
            alignTransform.localRotation = candidates[i];
            if (!TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds cb)) continue;

            float score = Mathf.Max(cb.size.x, cb.size.z) - cb.size.y * 1.4f;
            if (candidates[i] == Quaternion.identity) score += 2.0f;

            if (TryGetMatchingBounds(inst.transform, out Bounds wb, "wheel", "tire", "rim", "axle", "koles", "shina"))
            {
                bool wheelsAtBottom = wb.center.y < cb.center.y - 0.06f && wb.size.y < Mathf.Max(wb.size.x, wb.size.z) * 0.92f;
                score += wheelsAtBottom ? 1000f : -1000f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestRot = candidates[i];
            }
        }

        alignTransform.localRotation = prevRot;
        return bestRot;
    }

    private static bool TryGetMatchingBounds(Transform root, out Bounds combined, params string[] keywords)
    {
        combined = default;
        bool hasAny = false;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            Transform t = r.transform;
            bool match = false;
            while (t != null && t != root.parent)
            {
                string nm = t.name;
                for (int k = 0; k < keywords.Length; k++)
                {
                    if (nm.IndexOf(keywords[k], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        match = true;
                        break;
                    }
                }
                if (match) break;
                t = t.parent;
            }
            if (!match) continue;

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
        return hasAny;
    }

    public static GameObject SpawnFittedByMaxDim(
        Transform parent,
        string name,
        GameObject prefab,
        float targetMaxDim,
        Vector3 position,
        float yawDeg,
        bool worldSpace = true,
        bool groundBottom = true,
        bool alignLongestHorizontalToZ = true,
        bool addBoxCollider = false)
    {
        if (prefab == null) return null;
        return SpawnFittedInternal(
            parent, name, prefab,
            new Vector3(targetMaxDim, targetMaxDim, targetMaxDim),
            useMaxDimMode: true,
            uniformScale: true,
            position, yawDeg, worldSpace, groundBottom,
            alignLongestHorizontalToZ, addBoxCollider, clampBoxCollider: false);
    }

    public static GameObject SpawnFittedHorizontal(
        Transform parent,
        string name,
        GameObject prefab,
        Vector3 targetSize,
        Vector3 position,
        float yawDeg,
        bool worldSpace = true,
        bool groundBottom = true,
        bool uniformScale = true,
        bool alignLongestHorizontalToZ = true,
        bool addBoxCollider = false,
        bool clampBoxCollider = false)
    {
        if (prefab == null) return null;
        return SpawnFittedInternal(
            parent, name, prefab, targetSize,
            useMaxDimMode: false,
            uniformScale: uniformScale,
            position, yawDeg, worldSpace, groundBottom,
            alignLongestHorizontalToZ, addBoxCollider, clampBoxCollider);
    }

    private static GameObject SpawnFittedInternal(
        Transform parent,
        string name,
        GameObject prefab,
        Vector3 targetSize,
        bool useMaxDimMode,
        bool uniformScale,
        Vector3 position,
        float yawDeg,
        bool worldSpace,
        bool groundBottom,
        bool alignLongestHorizontalToZ,
        bool addBoxCollider,
        bool clampBoxCollider)
    {
        GameObject holder = new GameObject(name);
        holder.transform.position = Vector3.zero;
        holder.transform.rotation = Quaternion.identity;
        holder.transform.localScale = Vector3.one;

        GameObject align = new GameObject(name + "_Pivot");
        align.transform.SetParent(holder.transform, false);
        align.transform.localPosition = Vector3.zero;
        align.transform.localRotation = Quaternion.identity;
        align.transform.localScale = Vector3.one;

        // Preserve prefab's imported glTFast root localRotation and localScale (e.g., forklift, Ural-4320)!
        GameObject inst = Object.Instantiate(prefab, align.transform);
        inst.transform.localPosition = Vector3.zero;
        StripNonVisualComponents(inst, removeColliders: true);

        bool checkHorizontalAspect = !useMaxDimMode && alignLongestHorizontalToZ && Mathf.Max(targetSize.x, targetSize.z) > targetSize.y;
        Quaternion uprightRot = ComputeBestHorizontalUprightRotation(inst, align.transform, checkHorizontalAspect);
        align.transform.localRotation = uprightRot;

        if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds b))
        {
            if (alignLongestHorizontalToZ && b.size.x > b.size.z * 1.15f)
            {
                align.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * uprightRot;
                TronEnvironmentBuilder.TryComputeExactBounds(inst, out b);
            }

            float sx = Mathf.Max(0.001f, b.size.x);
            float sy = Mathf.Max(0.001f, b.size.y);
            float sz = Mathf.Max(0.001f, b.size.z);

            if (useMaxDimMode)
            {
                float maxDim = Mathf.Max(sx, Mathf.Max(sy, sz));
                float s = Mathf.Max(0.01f, targetSize.x / maxDim);
                align.transform.localScale = Vector3.one * s;
            }
            else if (uniformScale)
            {
                float s = Mathf.Min(
                    targetSize.x / sx,
                    Mathf.Min(targetSize.y / sy, targetSize.z / sz));
                align.transform.localScale = Vector3.one * Mathf.Max(0.005f, s);
            }
            else
            {
                align.transform.localScale = new Vector3(
                    Mathf.Max(0.005f, targetSize.x / sx),
                    Mathf.Max(0.005f, targetSize.y / sy),
                    Mathf.Max(0.005f, targetSize.z / sz));
            }

            Bounds optBounds = default;
            bool hasOptBounds = false;
            if (TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds fb))
            {
                float targetY = groundBottom ? -fb.min.y : -fb.center.y;
                align.transform.localPosition = new Vector3(-fb.center.x, targetY, -fb.center.z);
                optBounds = fb;
                hasOptBounds = true;

                if (addBoxCollider && TronEnvironmentBuilder.TryComputeExactBounds(inst, out Bounds cb))
                {
                    // To'siqlar ustidan va poyezd/binolar yonidan o'q otganda ko'rinmas havo to'smasligi uchun aniq ichki kolider:
                    bool tallNarrow = cb.size.y > Mathf.Max(cb.size.x, cb.size.z) * 1.75f && cb.size.y > 2.0f;
                    bool lowCover = cb.size.y <= 2.35f;
                    bool trainOrContainer = !lowCover && cb.size.y < 5.5f && Mathf.Max(cb.size.x, cb.size.z) >= 5.5f;

                    float mulX;
                    float mulZ;
                    float vertMul;
                    if (trainOrContainer)
                    {
                        // Poyezd/konteynerning eni bo'yicha yon chetlar qisqaradi (yonidan o'q bemalol o'tadi),
                        // uzunligi bo'yicha esa faqat old/orqa tumshuq qirrasi (~0.30m) kesiladi:
                        bool longAlongZ = cb.size.z >= cb.size.x;
                        float longLen = Mathf.Max(cb.size.x, cb.size.z);
                        float longMul = Mathf.Clamp((longLen - 0.60f) / Mathf.Max(1f, longLen), 0.84f, 0.96f);
                        mulX = longAlongZ ? 0.82f : longMul;
                        mulZ = longAlongZ ? longMul : 0.82f;
                        vertMul = 0.86f;
                    }
                    else
                    {
                        float horizMul = tallNarrow ? 0.50f : (lowCover ? 0.78f : 0.85f);
                        mulX = horizMul;
                        mulZ = horizMul;
                        vertMul = tallNarrow ? 0.86f : (lowCover ? 0.74f : 0.90f);
                    }

                    float topTrim = lowCover ? 0.05f : 0f;
                    float trimmedY = Mathf.Max(0.14f, cb.size.y * vertMul - topTrim);

                    BoxCollider bc = holder.AddComponent<BoxCollider>();
                    bc.center = new Vector3(cb.center.x, cb.min.y + trimmedY * 0.5f, cb.center.z);
                    bc.size = clampBoxCollider
                        ? new Vector3(
                            Mathf.Clamp(cb.size.x * mulX, 0.30f, 11f),
                            Mathf.Max(0.24f, trimmedY),
                            Mathf.Clamp(cb.size.z * mulZ, 0.30f, 22f))
                        : new Vector3(
                            Mathf.Max(0.14f, cb.size.x * mulX),
                            trimmedY,
                            Mathf.Max(0.14f, cb.size.z * mulZ));
                }
            }

            holder.transform.SetParent(parent, false);
            if (worldSpace)
            {
                holder.transform.position = position;
                holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            else
            {
                holder.transform.localPosition = position;
                holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            }

            if (hasOptBounds)
            {
                OptimizePropRendering(holder, optBounds, isWorldProp: worldSpace, forceCastShadows: false);
            }

            return holder;
        }

        holder.transform.SetParent(parent, false);
        if (worldSpace)
        {
            holder.transform.position = position;
            holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        }
        else
        {
            holder.transform.localPosition = position;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        }

        return holder;
    }
}
