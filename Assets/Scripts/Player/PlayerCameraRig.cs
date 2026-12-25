using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Call of Duty uslubidagi 1-shaxs (FPS) va [V] tugmasi bilan Resident Evil 3-shaxs (TPS)
/// kameralari orasida almashish tizimi (Zero-GC).
/// </summary>
public class PlayerCameraRig : MonoBehaviour
{
    [Header("Bog'lanishlar")]
    public PlayerMovement movement;
    public Transform cameraTransform;
    public GameObject fpsHandsRoot;
    public FpsWeaponController fpsWeapon;
    public WeaponHandMount tpsWeaponMount;

    [Header("1-shaxs (Call of Duty FPS)")]
    public bool startInFirstPerson = true;
    public bool lockFirstPerson = true;
    public bool showFirstPersonBody = true;
    public float fpsFov = 64f;
    public float fpsAimFov = 48f;

    [Header("Erkin yurish kamerasi (Resident Evil TPS)")]
    public float exploreDistance = 2.45f;
    public float exploreOffsetX = 0.48f;
    public float exploreOffsetY = 0.16f;
    public float exploreFov = 62f;

    [Header("Nishonga olish yaqinlashuvi (TPS Aim Zoom)")]
    public float aimDistance = 1.28f;
    public float aimOffsetX = 0.56f;
    public float aimOffsetY = 0.14f;
    public float aimFov = 48f;
    public float aimZoomSpeed = 12f;

    private static float cameraShakeAmount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetShakeStatic()
    {
        cameraShakeAmount = 0f;
        cachedLowerCapMat = null;
    }

    public static void AddCameraShake(float amount)
    {
        cameraShakeAmount = Mathf.Clamp(cameraShakeAmount + amount, 0f, 1.8f);
    }

    [Header("Devor to'qnashuvi")]
    public float collisionRadius = 0.22f;
    public float minCameraDistance = 0.55f;

    public bool IsFirstPerson { get; private set; }
    public bool IsThirdPerson => !IsFirstPerson;

    private Camera cachedCamera;
    private Renderer[] bodyRenderers;
    private readonly System.Collections.Generic.List<Renderer> fpsLowerBodyRenderers = new System.Collections.Generic.List<Renderer>(4);
    private static Material cachedLowerCapMat;
    private bool lowerBodyBuilt;
    private Animator bodyAnimator;
    private Transform bodyVisualRoot;
    private Transform bodySpineBone;
    private Vector3 bodyDefaultLocalPos;
    private bool bodyDefaultPosCaptured;
    private bool hasHideableUpperBones;
    private float aimBlend;
    private bool wasDead;
    private float deathFallTimer;
    private float deathRollSign = 1f;
    private float deathStartYaw;
    private float deathStartPitch;
    private Vector3 deathGroundPos;

    private static readonly int IsDeadHash = Animator.StringToHash("IsDead");

    public void SetBodyRenderers(Renderer[] renderers)
    {
        bodyRenderers = renderers;
        CacheFirstPersonBodyRig();
        ApplyBodyVisibility();
    }

    private void CacheFirstPersonBodyRig()
    {
        if (bodyAnimator == null) bodyAnimator = GetComponentInChildren<Animator>();
        if (bodyVisualRoot == null && bodyAnimator != null)
        {
            bodyVisualRoot = bodyAnimator.transform;
            while (bodyVisualRoot.parent != null && bodyVisualRoot.parent != transform)
            {
                bodyVisualRoot = bodyVisualRoot.parent;
            }
            if (!bodyDefaultPosCaptured && bodyVisualRoot != null)
            {
                bodyDefaultLocalPos = bodyVisualRoot.localPosition;
                bodyDefaultPosCaptured = true;
            }
        }

        if (bodyAnimator != null && bodyAnimator.isHuman)
        {
            hasHideableUpperBones = true;
            bodyAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bodySpineBone = bodyAnimator.GetBoneTransform(HumanBodyBones.Spine);
        }
    }

    private void EnsureFpsLowerBodyRenderers()
    {
        if (lowerBodyBuilt || bodyRenderers == null || bodyAnimator == null || !bodyAnimator.isHuman) return;
        lowerBodyBuilt = true;

        Transform pelvis = bodyAnimator.GetBoneTransform(HumanBodyBones.Hips);
        float cutY = pelvis != null ? bodyAnimator.transform.InverseTransformPoint(pelvis.position).y + 0.16f : 1.04f;
        int capBoneIdx = -1;

        if (cachedLowerCapMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cachedLowerCapMat = new Material(sh) { color = new Color(0.08f, 0.09f, 0.11f) };
            if (cachedLowerCapMat.HasProperty("_BaseColor")) cachedLowerCapMat.SetColor("_BaseColor", new Color(0.08f, 0.09f, 0.11f));
            if (cachedLowerCapMat.HasProperty("_Smoothness")) cachedLowerCapMat.SetFloat("_Smoothness", 0.12f);
            if (cachedLowerCapMat.HasProperty("_Cull")) cachedLowerCapMat.SetFloat("_Cull", 0f);
        }

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            SkinnedMeshRenderer smr = bodyRenderers[i] as SkinnedMeshRenderer;
            if (smr == null || smr.sharedMesh == null) continue;
            if (capBoneIdx < 0 && pelvis != null && smr.bones != null)
            {
                for (int b = 0; b < smr.bones.Length; b++)
                {
                    if (smr.bones[b] == pelvis) { capBoneIdx = b; break; }
                }
            }
            if (!TryBuildFpsLowerBodyMesh(smr.sharedMesh, smr.bones, cutY, capBoneIdx, out Mesh legsMesh, out bool addedCapSubmesh)) continue;

            GameObject cloneGo = new GameObject(smr.gameObject.name + "_FpsLegsOnly");
            cloneGo.transform.SetParent(smr.transform.parent, false);
            cloneGo.transform.localPosition = smr.transform.localPosition;
            cloneGo.transform.localRotation = smr.transform.localRotation;
            cloneGo.transform.localScale = smr.transform.localScale;
            cloneGo.layer = smr.gameObject.layer;

            SkinnedMeshRenderer legSmr = cloneGo.AddComponent<SkinnedMeshRenderer>();
            legSmr.sharedMesh = legsMesh;
            legSmr.bones = smr.bones;
            legSmr.rootBone = smr.rootBone;
            if (addedCapSubmesh)
            {
                Material[] origMats = smr.sharedMaterials;
                Material[] withCap = new Material[origMats.Length + 1];
                for (int m = 0; m < origMats.Length; m++) withCap[m] = origMats[m];
                withCap[origMats.Length] = cachedLowerCapMat;
                legSmr.sharedMaterials = withCap;
            }
            else
            {
                legSmr.sharedMaterials = smr.sharedMaterials;
            }
            legSmr.shadowCastingMode = ShadowCastingMode.Off;
            legSmr.receiveShadows = smr.receiveShadows;
            legSmr.updateWhenOffscreen = true;
            legSmr.quality = smr.quality;
            fpsLowerBodyRenderers.Add(legSmr);
        }
    }

    private static bool TryBuildFpsLowerBodyMesh(Mesh src, Transform[] bones, float cutHeightLocal, int hipsBoneIdx, out Mesh legsMesh, out bool addedCapSubmesh)
    {
        legsMesh = null;
        addedCapSubmesh = false;
        if (src == null || !src.isReadable || bones == null) return false;

        Matrix4x4[] bindPoses = src.bindposes;
        BoneWeight[] weights = src.boneWeights;
        Vector3[] verts = src.vertices;
        if (bindPoses == null || weights == null || verts == null) return false;
        if (bones.Length != bindPoses.Length || weights.Length != verts.Length) return false;

        // Qorin/ko'krak, yelka, qo'l, bo'yin va bosh suyaklarini olib tashlaymiz — pastga qaraganda FAQAT belidan pastki (oyoq va etiklar) ko'rinadi:
        bool[] isUpperBone = new bool[bones.Length];
        int fallbackHipsIdx = hipsBoneIdx >= 0 ? hipsBoneIdx : 0;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            string n = bones[i].name;
            if (hipsBoneIdx < 0 && n.IndexOf("Hips", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fallbackHipsIdx = i;
            }
            if (n.IndexOf("Spine1", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Spine2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Chest", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Neck", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Shoulder", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Clavicle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Arm", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Hand", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Thumb", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Index", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Middle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Ring", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Pinky", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Little", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                isUpperBone[i] = true;
            }
        }

        bool[] cullVert = new bool[verts.Length];
        for (int v = 0; v < verts.Length; v++)
        {
            BoneWeight bw = weights[v];
            float upperW = 0f;
            if (bw.boneIndex0 >= 0 && bw.boneIndex0 < isUpperBone.Length && isUpperBone[bw.boneIndex0]) upperW += bw.weight0;
            if (bw.boneIndex1 >= 0 && bw.boneIndex1 < isUpperBone.Length && isUpperBone[bw.boneIndex1]) upperW += bw.weight1;
            if (bw.boneIndex2 >= 0 && bw.boneIndex2 < isUpperBone.Length && isUpperBone[bw.boneIndex2]) upperW += bw.weight2;
            if (bw.boneIndex3 >= 0 && bw.boneIndex3 < isUpperBone.Length && isUpperBone[bw.boneIndex3]) upperW += bw.weight3;

            if (upperW >= 0.35f || verts[v].y > cutHeightLocal)
            {
                cullVert[v] = true;
            }
        }

        legsMesh = Instantiate(src);
        int origSubCount = legsMesh.subMeshCount;
        int keptTotal = 0;
        var keptEdges = new System.Collections.Generic.HashSet<long>();
        var culledEdges = new System.Collections.Generic.HashSet<long>();
        var keptOrderedEdges = new System.Collections.Generic.List<long>(256);

        for (int sub = 0; sub < origSubCount; sub++)
        {
            int[] tris = legsMesh.GetTriangles(sub);
            var kept = new System.Collections.Generic.List<int>(tris.Length / 2);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                if (cullVert[a] || cullVert[b] || cullVert[c])
                {
                    AddEdgePair(culledEdges, a, b);
                    AddEdgePair(culledEdges, b, c);
                    AddEdgePair(culledEdges, c, a);
                    continue;
                }
                kept.Add(a);
                kept.Add(b);
                kept.Add(c);

                long e1 = PackEdge(a, b);
                long e2 = PackEdge(b, c);
                long e3 = PackEdge(c, a);
                keptEdges.Add(e1);
                keptEdges.Add(e2);
                keptEdges.Add(e3);
                keptOrderedEdges.Add(e1);
                keptOrderedEdges.Add(e2);
                keptOrderedEdges.Add(e3);
            }
            keptTotal += kept.Count;
            legsMesh.SetTriangles(kept, sub);
        }

        if (keptTotal < 60)
        {
            DestroyImmediate(legsMesh);
            legsMesh = null;
            return false;
        }

        // Kesilgan bel halqasining ichi bo'sh ko'rinmasligi uchun chegara qirralarini to'q mato bilan yopamiz:
        var rimPairs = new System.Collections.Generic.List<int>(128);
        Vector3 rimSum = Vector3.zero;
        int rimCount = 0;
        for (int i = 0; i < keptOrderedEdges.Count; i++)
        {
            long e = keptOrderedEdges[i];
            int u = (int)(e >> 32);
            int v = (int)(uint)e;
            long rev = PackEdge(v, u);
            if (!keptEdges.Contains(rev) && culledEdges.Contains(rev))
            {
                rimPairs.Add(u);
                rimPairs.Add(v);
                rimSum += verts[u] + verts[v];
                rimCount += 2;
            }
        }

        if (rimPairs.Count >= 6 && rimCount > 0)
        {
            Vector3 capCenter = (rimSum / rimCount) - Vector3.up * 0.015f;
            int oldCount = verts.Length;
            int capIdx = oldCount;

            Vector3[] newVerts = new Vector3[oldCount + 1];
            System.Array.Copy(verts, newVerts, oldCount);
            newVerts[capIdx] = capCenter;
            legsMesh.vertices = newVerts;

            Vector3[] norms = legsMesh.normals;
            if (norms != null && norms.Length == oldCount)
            {
                Vector3[] newNorms = new Vector3[oldCount + 1];
                System.Array.Copy(norms, newNorms, oldCount);
                newNorms[capIdx] = Vector3.up;
                legsMesh.normals = newNorms;
            }

            Vector2[] uvs = legsMesh.uv;
            if (uvs != null && uvs.Length == oldCount)
            {
                Vector2[] newUvs = new Vector2[oldCount + 1];
                System.Array.Copy(uvs, newUvs, oldCount);
                newUvs[capIdx] = Vector2.zero;
                legsMesh.uv = newUvs;
            }

            Vector4[] tangents = legsMesh.tangents;
            if (tangents != null && tangents.Length == oldCount)
            {
                Vector4[] newTan = new Vector4[oldCount + 1];
                System.Array.Copy(tangents, newTan, oldCount);
                newTan[capIdx] = new Vector4(1f, 0f, 0f, 1f);
                legsMesh.tangents = newTan;
            }

            Vector2[] uv2 = legsMesh.uv2;
            if (uv2 != null && uv2.Length == oldCount)
            {
                Vector2[] newUv2 = new Vector2[oldCount + 1];
                System.Array.Copy(uv2, newUv2, oldCount);
                newUv2[capIdx] = Vector2.zero;
                legsMesh.uv2 = newUv2;
            }

            Color32[] cols = legsMesh.colors32;
            if (cols != null && cols.Length == oldCount)
            {
                Color32[] newCols = new Color32[oldCount + 1];
                System.Array.Copy(cols, newCols, oldCount);
                newCols[capIdx] = new Color32(255, 255, 255, 255);
                legsMesh.colors32 = newCols;
            }

            BoneWeight[] newWeights = new BoneWeight[oldCount + 1];
            System.Array.Copy(weights, newWeights, oldCount);
            newWeights[capIdx] = new BoneWeight { boneIndex0 = fallbackHipsIdx, weight0 = 1f };
            legsMesh.boneWeights = newWeights;

            var capTris = new System.Collections.Generic.List<int>((rimPairs.Count / 2) * 3);
            for (int i = 0; i + 1 < rimPairs.Count; i += 2)
            {
                int u = rimPairs[i];
                int v = rimPairs[i + 1];
                capTris.Add(capIdx);
                capTris.Add(v);
                capTris.Add(u);
            }

            legsMesh.subMeshCount = origSubCount + 1;
            legsMesh.SetTriangles(capTris, origSubCount);
            addedCapSubmesh = true;
        }

        legsMesh.name = src.name + "_FpsLegsOnly";
        legsMesh.RecalculateBounds();
        return true;
    }

    private static long PackEdge(int a, int b) => ((long)a << 32) | (uint)b;

    private static void AddEdgePair(System.Collections.Generic.HashSet<long> set, int a, int b)
    {
        set.Add(PackEdge(a, b));
    }

    void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        IsFirstPerson = startInFirstPerson && fpsHandsRoot != null;
    }

    void Start()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.ExternalCameraControl = true;
            if (cameraTransform == null) cameraTransform = movement.cameraTransform;
        }

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform != null)
        {
            cameraTransform.SetParent(null, true);
            cachedCamera = cameraTransform.GetComponent<Camera>();
            if (cachedCamera != null)
            {
                cachedCamera.nearClipPlane = 0.02f;
            }
        }

        bodyAnimator = GetComponentInChildren<Animator>();
        CacheFirstPersonBodyRig();
        SetFirstPerson(startInFirstPerson && fpsHandsRoot != null);
    }

    void Update()
    {
        if (lockFirstPerson) return;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.vKey.wasPressedThisFrame)
        {
            if (fpsHandsRoot != null || IsFirstPerson)
            {
                SetFirstPerson(!IsFirstPerson);
            }
        }
    }

    public void SetFirstPerson(bool firstPerson)
    {
        if (firstPerson && fpsHandsRoot == null) firstPerson = false;

        IsFirstPerson = firstPerson;
        if (movement != null)
        {
            movement.IsFirstPersonMode = firstPerson;
        }

        if (fpsHandsRoot != null)
        {
            fpsHandsRoot.SetActive(firstPerson);
        }

        if (tpsWeaponMount != null)
        {
            tpsWeaponMount.enableToggleKey = !firstPerson;
            tpsWeaponMount.EnableIk = !firstPerson;
            if (tpsWeaponMount.equippedWeapon != null)
            {
                tpsWeaponMount.equippedWeapon.gameObject.SetActive(!firstPerson);
            }
        }

        ApplyBodyVisibility();
    }

    private void ApplyBodyVisibility()
    {
        if (bodyRenderers == null) return;
        if (bodyAnimator == null || !hasHideableUpperBones) CacheFirstPersonBodyRig();

        EnsureFpsLowerBodyRenderers();
        bool hasCleanLegs = fpsLowerBodyRenderers.Count > 0;
        bool showFps = IsFirstPerson && showFirstPersonBody;

        // 1. Asosiy to'liq askar tanasi (boshingiz, qo'lingiz, qurolingiz):
        //    1-shaxsda faqat ShadowsOnly (shunda yerda soyangiz DOIMO boshli va qurolli bo'ladi, ikki tana ustma-ust chiqmaydi!).
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            Renderer r = bodyRenderers[i];
            if (r == null) continue;
            if (IsFirstPerson)
            {
                r.enabled = true;
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            else
            {
                r.enabled = true;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        // 2. Ko'rinadigan toza pastki tana (faqat bel, oyoq va etiklar — yuqori tana/yelka kesiklari yo'q!):
        for (int i = 0; i < fpsLowerBodyRenderers.Count; i++)
        {
            Renderer lr = fpsLowerBodyRenderers[i];
            if (lr == null) continue;
            lr.enabled = showFps && hasCleanLegs;
            lr.shadowCastingMode = ShadowCastingMode.Off;
        }

        if (!showFps || !hasCleanLegs)
        {
            RestoreUpperBodyBonesAndPos();
        }
    }

    private void ApplyFirstPersonBodyPose()
    {
        if (!showFirstPersonBody || fpsLowerBodyRenderers.Count == 0) return;

        // Qorin/bel sal orqaga tortiladi va Spine orqaga yengil bukiladi, shunda pastga qaraganda FAQAT beldan pastki qism ko'rinadi (kesik cheti kamera ostida qoladi):
        if (bodyVisualRoot != null && bodyDefaultPosCaptured)
        {
            float backZ = -0.22f;
            if (movement != null)
            {
                if (movement.IsSliding) backZ = -0.30f;
                else if (!movement.IsGrounded) backZ = -0.28f;
                else if (movement.IsCrouching) backZ = -0.25f;
            }
            Vector3 targetLocal = bodyDefaultLocalPos + new Vector3(0f, 0f, backZ);
            bodyVisualRoot.localPosition = Vector3.Lerp(bodyVisualRoot.localPosition, targetLocal, Time.deltaTime * 18f);
        }
        if (bodySpineBone != null)
        {
            bodySpineBone.rotation = Quaternion.AngleAxis(-12f, transform.right) * bodySpineBone.rotation;
        }
    }

    private void RestoreUpperBodyBonesAndPos()
    {
        if (bodyVisualRoot != null && bodyDefaultPosCaptured)
        {
            bodyVisualRoot.localPosition = bodyDefaultLocalPos;
        }
    }

    void LateUpdate()
    {
        if (movement == null || cameraTransform == null) return;

        bool isDead = ArenaMatchManager.Instance != null && ArenaMatchManager.Instance.IsLocalDead;
        if (isDead)
        {
            if (!wasDead)
            {
                wasDead = true;
                deathFallTimer = 0f;
                deathRollSign = Random.value < 0.5f ? -1f : 1f;
                deathStartYaw = movement.CameraYaw;
                deathStartPitch = movement.CameraPitch;
                deathGroundPos = transform.position;
                RestoreUpperBodyBonesAndPos();
                for (int i = 0; i < fpsLowerBodyRenderers.Count; i++)
                {
                    if (fpsLowerBodyRenderers[i] != null) fpsLowerBodyRenderers[i].enabled = false;
                }
                if (fpsHandsRoot != null) fpsHandsRoot.SetActive(false);
                if (bodyAnimator != null && bodyAnimator.isActiveAndEnabled)
                {
                    bodyAnimator.SetBool(IsDeadHash, true);
                }
            }

            deathFallTimer = Mathf.Min(0.75f, deathFallTimer + Time.deltaTime);
            float u = Mathf.Clamp01(deathFallTimer / 0.58f);
            float fallEase = u * u;
            float bounce = deathFallTimer > 0.58f
                ? Mathf.Sin(((deathFallTimer - 0.58f) / 0.17f) * Mathf.PI) * 0.06f
                : 0f;

            float eyeY = Mathf.Lerp(movement.CurrentCamY, 0.22f, fallEase) + bounce;
            Vector3 sideShift = Quaternion.Euler(0f, deathStartYaw, 0f) * Vector3.right * (deathRollSign * 0.35f * fallEase);
            cameraTransform.position = deathGroundPos + Vector3.up * eyeY + sideShift;

            float smoothT = Mathf.SmoothStep(0f, 1f, u);
            float roll = Mathf.Lerp(0f, deathRollSign * 72f, smoothT);
            float pitch = Mathf.Lerp(deathStartPitch, -14f, smoothT);
            cameraTransform.rotation = Quaternion.Euler(pitch, deathStartYaw, roll);

            if (cachedCamera != null)
            {
                cachedCamera.fieldOfView = Mathf.Lerp(cachedCamera.fieldOfView, fpsFov + 8f, Time.deltaTime * 6f);
            }
            return;
        }
        else if (wasDead)
        {
            wasDead = false;
            deathFallTimer = 0f;
            if (fpsHandsRoot != null) fpsHandsRoot.SetActive(IsFirstPerson);
            ApplyBodyVisibility();
            if (bodyAnimator != null && bodyAnimator.isActiveAndEnabled)
            {
                bodyAnimator.SetBool(IsDeadHash, false);
            }
        }

        aimBlend = Mathf.MoveTowards(aimBlend, movement.IsAiming ? 1f : 0f, Time.deltaTime * aimZoomSpeed);

        if (IsFirstPerson)
        {
            float recoilPitch = fpsWeapon != null ? fpsWeapon.CameraRecoilPitch : 0f;
            float recoilRoll = fpsWeapon != null ? fpsWeapon.CameraRecoilRoll : 0f;
            float shakePower = cameraShakeAmount * cameraShakeAmount;
            Vector3 shakePos = Vector3.zero;
            Vector3 shakeEuler = Vector3.zero;
            if (cameraShakeAmount > 0.001f)
            {
                shakePos = new Vector3(
                    Random.Range(-0.045f, 0.045f) * shakePower,
                    Random.Range(-0.045f, 0.045f) * shakePower,
                    Random.Range(-0.025f, 0.025f) * shakePower);
                shakeEuler = new Vector3(
                    Random.Range(-2.6f, 2.6f) * shakePower,
                    Random.Range(-2.0f, 2.0f) * shakePower,
                    Random.Range(-3.2f, 3.2f) * shakePower);
                cameraShakeAmount = Mathf.MoveTowards(cameraShakeAmount, 0f, Time.deltaTime * 3.2f);
            }

            float pitch = Mathf.Clamp(movement.CameraPitch - recoilPitch + shakeEuler.x, -82f, 82f);
            Quaternion camRot = Quaternion.Euler(pitch, movement.CameraYaw + shakeEuler.y, recoilRoll + movement.CameraRollTilt + shakeEuler.z);

            // Ko'z kamerasi sal oldinda (+0.08m), qorin/bel esa orqada (-0.22m), shuning uchun pastga qaraganda faqat belidan pastki oyoqlar ko'rinadi:
            Vector3 eyeFlatFwd = Quaternion.Euler(0f, movement.CameraYaw, 0f) * Vector3.forward;
            float downLookLean = Mathf.Clamp01(pitch / 80f) * 0.03f;
            float fwdEyeOffset = (movement.IsCrouching ? 0.07f : 0.09f) + downLookLean;

            Vector3 eyePos = transform.position
                + Vector3.up * (movement.CurrentCamY + movement.BobOffsetY)
                + transform.right * movement.BobOffsetX
                + eyeFlatFwd * fwdEyeOffset
                + shakePos;

            cameraTransform.position = eyePos;
            cameraTransform.rotation = camRot;

            ApplyFirstPersonBodyPose();

            if (tpsWeaponMount != null)
            {
                tpsWeaponMount.EnableUpperBodyAimLookAt = true;
                tpsWeaponMount.IsAimingStance = movement.IsAiming;
                tpsWeaponMount.AimLookAtWorldPos = eyePos + (camRot * Vector3.forward) * 18f;
            }

            if (cachedCamera != null)
            {
                float moveFovBoost = movement.IsSliding ? 3.5f : (movement.IsTacSprinting ? 4.0f : (movement.IsSprinting ? 2.0f : 0f));
                float baseFov = fpsFov + moveFovBoost;
                float targetAimFov = fpsWeapon != null ? fpsWeapon.ActiveAdsFov : fpsAimFov;
                cachedCamera.fieldOfView = Mathf.Lerp(cachedCamera.fieldOfView, Mathf.Lerp(baseFov, targetAimFov, aimBlend), Time.deltaTime * 11f);
            }
            return;
        }

        float dist = Mathf.Lerp(exploreDistance, aimDistance, aimBlend);
        float offX = Mathf.Lerp(exploreOffsetX, aimOffsetX, aimBlend);
        float offY = Mathf.Lerp(exploreOffsetY, aimOffsetY, aimBlend);
        float fov = Mathf.Lerp(exploreFov, aimFov, aimBlend);

        Quaternion tpsRot = Quaternion.Euler(movement.CameraPitch, movement.CameraYaw, 0f);
        Vector3 worldPivot = transform.position + Vector3.up * (movement.CurrentCamY + movement.BobOffsetY * 0.35f);
        Vector3 desiredOffset = tpsRot * new Vector3(offX, offY, -dist);
        Vector3 worldDesired = worldPivot + desiredOffset;

        cameraTransform.position = ResolveCollision(worldPivot, worldDesired);
        cameraTransform.rotation = tpsRot;

        if (cachedCamera != null)
        {
            cachedCamera.fieldOfView = fov;
        }
    }

    private Vector3 ResolveCollision(Vector3 pivot, Vector3 desired)
    {
        Vector3 dir = desired - pivot;
        float dist = dir.magnitude;
        if (dist <= 0.05f) return desired;

        Vector3 dirNorm = dir / dist;
        if (Physics.SphereCast(pivot, collisionRadius, dirNorm, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore) &&
            !hit.transform.IsChildOf(transform))
        {
            float clamped = Mathf.Max(minCameraDistance, hit.distance - 0.08f);
            return pivot + dirNorm * clamped;
        }

        return desired;
    }
}
