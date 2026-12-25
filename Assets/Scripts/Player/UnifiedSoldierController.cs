using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Yagona To'liq Askar Personaji (MainSoldier) boshqaruvchisi:
/// - Bitta Soldier.fbx skeleti ustida 1-shaxs (FPS) va 3-shaxs (TPS) — [V] tugmasi bilan almashadi
/// - Qadamga 1:1 moslangan Walk/Run/Sprint/Crouch tezliklari (oyoq sirpanmaydi)
/// - 2 qatlamli Animator: Base Layer (oyoq) + UpperBody AvatarMask (suyakli Reload/Fire/Grenade/Melee)
/// - O'qlashda magazin to'g'ridan-to'g'ri chap qo'l suyagiga (LeftHandMagSocket) ulanadi va 3 bosqichli ovoz chalinadi.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class UnifiedSoldierController : MonoBehaviour
{
    [Header("Kamera rejimi ([V] bilan almashtirish)")]
    public bool startInThirdPerson = true;
    public Camera playerCamera;
    public float mouseSensitivity = 0.14f;
    public float minPitch = -50f;
    public float maxPitch = 60f;

    [Header("3-shaxs (TPS) kamera sozlamalari")]
    public Vector3 tpsPivotOffset = new Vector3(0f, 1.56f, 0f);
    public Vector3 tpsShoulderOffset = new Vector3(0.46f, 0.08f, -2.45f);
    public Vector3 tpsAdsShoulderOffset = new Vector3(0.40f, 0.10f, -1.32f);
    public float tpsFov = 62f;
    public float adsFov = 46f;

    [Header("1-shaxs (FPS) haqiqiy animatsiyali qo'l va qurol")]
    public bool useBakedFpsHandsInFirstPerson = true;
    public string fpsHandsResourcePath = "Weapons/AK74M_New_FPS_Hands";
    public Vector3 fpsEyeLocalOffset = new Vector3(0.0f, 0.04f, 0.06f);
    public float fpsFov = 68f;

    [Header("Qadamga moslangan harakat tezliklari")]
    public float walkSpeed = 2.05f;
    public float runSpeed = 4.15f;
    public float sprintSpeed = 6.05f;
    public float crouchSpeed = 1.80f;
    public float moveAcceleration = 16f;
    public float jumpHeight = 1.18f;
    public float gravity = -22f;

    [Header("Qurol va O'q-dori")]
    public int magSize = 30;
    public int reserveAmmo = 150;
    public bool autoRefillReserveInWorkshop = true;
    public float fireRate = 0.105f;
    public float reloadFallbackDuration = 2.85f;

    public bool IsThirdPerson { get; private set; }

    private CharacterController cc;
    private Animator animator;
    private SoldierAnimationRigDriver rigDriver;
    private WeaponHandMount handMount;
    private Transform headBone;
    private Transform muzzlePoint;
    private Light muzzleLight;
    private AudioSource weaponAudio;
    private Transform fpsViewmodelPivot;
    private FpsViewmodelRig fpsViewmodel;
    private Renderer[] worldBodyRenderers;
    private Renderer[] fpsHandsRenderers;
    private float fpsAdsBlend;
    private float fpsRecoilKick;
    private float fpsBobTimer;
    private Vector3 fpsSwayEuler;
    private float activeReloadDuration = 2.85f;
    private bool reloadIsEmpty;
    private bool fpsPlayedMagOut;
    private bool fpsPlayedMagIn;
    private bool fpsPlayedBoltRack;
    private bool lastFpsMoving;
    private bool lastFpsSprinting;
    private Vector2 frameMouseDelta;

    private float yaw;
    private float pitch;
    private float verticalVel;
    private Vector3 horizVelocity;
    private bool isCrouching;
    private bool isWalkToggle;
    private bool isAiming;
    private bool isReloading;
    private bool sawUpperReloadState;
    private float reloadElapsed;
    private float nextFireTime;
    private float muzzleFlashTimer;
    private float enterCarTimer;
    private float footstepTimer;
    private int footstepIdx;
    private int currentAmmo;
    private float currentFov;
    private float prevYaw;
    private float yawTurnSpeed;
    private Vector3 smoothedCamPos;
    private Vector3 latestFpsEyePos;
    private Quaternion latestLookRot = Quaternion.identity;
    private bool camPosInitialized;

    private Texture2D uiTex;
    private GUIStyle panelLabelStyle;
    private GUIStyle titleStyle;
    private GUIStyle ammoStyle;

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int VerticalVelHash = Animator.StringToHash("VerticalVel");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
    private static readonly int IsEnteringCarHash = Animator.StringToHash("IsEnteringCar");
    private static readonly int TurnLeftHash = Animator.StringToHash("TurnLeft");
    private static readonly int TurnRightHash = Animator.StringToHash("TurnRight");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int ReloadHash = Animator.StringToHash("Reload");
    private static readonly int FireHash = Animator.StringToHash("Fire");
    private static readonly int ThrowGrenadeHash = Animator.StringToHash("ThrowGrenade");
    private static readonly int MeleeHash = Animator.StringToHash("Melee");
    private static readonly int EquipHash = Animator.StringToHash("Equip");
    private static readonly int HolsterHash = Animator.StringToHash("Holster");
    private static readonly int HitReactHash = Animator.StringToHash("HitReact");
    private static readonly int FpsIsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int FpsIsSprintingHash = Animator.StringToHash("IsSprinting");
    private static readonly int FpsShootHash = Animator.StringToHash("Shoot");
    private static readonly int FpsReloadHash = Animator.StringToHash("Reload");
    private static readonly int FpsReloadEmptyHash = Animator.StringToHash("ReloadEmpty");
    private static readonly int FpsTakeHash = Animator.StringToHash("Take");

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        rigDriver = GetComponent<SoldierAnimationRigDriver>();
        handMount = GetComponentInChildren<WeaponHandMount>();
        if (playerCamera == null) playerCamera = Camera.main;

        weaponAudio = gameObject.AddComponent<AudioSource>();
        weaponAudio.playOnAwake = false;
        weaponAudio.spatialBlend = 0f;
        weaponAudio.volume = 0.85f;
    }

    void Start()
    {
        IsThirdPerson = startInThirdPerson;
        currentAmmo = magSize;
        yaw = transform.eulerAngles.y;
        prevYaw = yaw;
        currentFov = IsThirdPerson ? tpsFov : fpsFov;

        if (animator != null && animator.isHuman)
        {
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        if (rigDriver != null)
        {
            rigDriver.InitializeRuntime();
            rigDriver.OnReloadBoneEvent += HandleReloadBoneAudio;
            if (rigDriver.weaponRoot != null)
            {
                BindMuzzle(rigDriver.weaponRoot);
            }
            if (handMount != null)
            {
                handMount.enableToggleKey = false;
            }
        }
        else if (handMount != null)
        {
            handMount.enableToggleKey = false;
            handMount.OnReloadBoneEvent += HandleReloadBoneAudio;
            if (handMount.equippedWeapon == null)
            {
                EquipDefaultRifle();
            }
            else
            {
                BindMuzzle(handMount.equippedWeapon);
            }
        }

        if (playerCamera != null)
        {
            playerCamera.nearClipPlane = 0.02f;
        }

        if (useBakedFpsHandsInFirstPerson)
        {
            SetupBakedFpsHands();
        }
        CollectWorldBodyRenderers();
        ApplyPerspectiveVisibility();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void SetupBakedFpsHands()
    {
        if (playerCamera == null) return;

        Transform existingPivot = playerCamera.transform.Find("FpsViewmodelPivot");
        if (existingPivot != null)
        {
            fpsViewmodelPivot = existingPivot;
            fpsViewmodel = existingPivot.GetComponentInChildren<FpsViewmodelRig>(true);
        }

        if (fpsViewmodel == null)
        {
            GameObject prefab = Resources.Load<GameObject>(fpsHandsResourcePath);
            if (prefab == null) prefab = Resources.Load<GameObject>("Weapons/AK74M_New_FPS_Hands");
            if (prefab == null) return;

            if (fpsViewmodelPivot == null)
            {
                GameObject pivotGo = new GameObject("FpsViewmodelPivot");
                pivotGo.transform.SetParent(playerCamera.transform, false);
                pivotGo.transform.localPosition = Vector3.zero;
                pivotGo.transform.localRotation = Quaternion.identity;
                fpsViewmodelPivot = pivotGo.transform;
            }

            GameObject inst = Instantiate(prefab, fpsViewmodelPivot);
            inst.name = "AK74M_New_FPS_Hands";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) Destroy(c);
            foreach (Light l in inst.GetComponentsInChildren<Light>(true)) Destroy(l);
            foreach (AudioListener al in inst.GetComponentsInChildren<AudioListener>(true)) Destroy(al);
            foreach (Collider col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);

            fpsViewmodel = inst.GetComponent<FpsViewmodelRig>();
            if (fpsViewmodel != null && fpsViewmodel.animator == null)
            {
                fpsViewmodel.animator = inst.GetComponentInChildren<Animator>(true);
            }
        }

        if (fpsViewmodel == null) return;

        // Yelka yenglarining ochiq uchini uzaytirib yopamiz (ochiq bo'shliq ko'rinmasligi uchun):
        SkinnedMeshRenderer[] smrs = fpsViewmodel.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            SkinnedMeshRenderer smr = smrs[i];
            if (smr == null || smr.sharedMesh == null) continue;
            if (!smr.sharedMesh.isReadable) continue;
            if (smr.sharedMesh.name != null &&
                (smr.sharedMesh.name.IndexOf("_SleevesSealed", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 smr.sharedMesh.name.IndexOf("_ArmsClean", System.StringComparison.OrdinalIgnoreCase) >= 0))
            {
                continue;
            }
            bool isArms = smr.name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                          (smr.sharedMaterial != null && smr.sharedMaterial.name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (isArms && FpsViewmodelRig.TryExtendAndCapArmSleeves(smr.sharedMesh, smr.bones, out Mesh extended))
            {
                smr.sharedMesh = extended;
                smr.updateWhenOffscreen = true;
            }
        }

        if (fpsViewmodel.animator != null)
        {
            fpsViewmodel.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        fpsHandsRenderers = fpsViewmodel.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < fpsHandsRenderers.Length; i++)
        {
            if (fpsHandsRenderers[i] != null)
            {
                fpsHandsRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }

    private void CollectWorldBodyRenderers()
    {
        Renderer[] all = GetComponentsInChildren<Renderer>(true);
        var list = new System.Collections.Generic.List<Renderer>(all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            if (fpsViewmodelPivot != null && r.transform.IsChildOf(fpsViewmodelPivot)) continue;
            list.Add(r);
        }
        worldBodyRenderers = list.ToArray();
    }

    private void ApplyPerspectiveVisibility()
    {
        bool weaponEquipped = rigDriver != null
            ? rigDriver.IsWeaponEquipped
            : (handMount == null || handMount.IsWeaponEquipped);
        bool useBakedFps = !IsThirdPerson && fpsViewmodel != null;

        if (worldBodyRenderers != null)
        {
            ShadowCastingMode mode = useBakedFps ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            for (int i = 0; i < worldBodyRenderers.Length; i++)
            {
                if (worldBodyRenderers[i] != null)
                {
                    worldBodyRenderers[i].shadowCastingMode = mode;
                }
            }
        }

        if (fpsHandsRenderers != null)
        {
            bool showFpsHands = useBakedFps && weaponEquipped;
            for (int i = 0; i < fpsHandsRenderers.Length; i++)
            {
                if (fpsHandsRenderers[i] != null)
                {
                    fpsHandsRenderers[i].enabled = showFpsHands;
                }
            }
        }

        if (headBone != null)
        {
            // Baked FPS qo'llar yoniq bo'lganda bosh soyasi ham to'liq chiqishi uchun normal o'lchamda qoladi:
            headBone.localScale = (!IsThirdPerson && !useBakedFps) ? new Vector3(0.001f, 0.001f, 0.001f) : Vector3.one;
        }

        if (playerCamera != null)
        {
            playerCamera.nearClipPlane = !IsThirdPerson ? 0.02f : 0.05f;
        }
    }

    void OnDestroy()
    {
        if (rigDriver != null)
        {
            rigDriver.OnReloadBoneEvent -= HandleReloadBoneAudio;
        }
        if (handMount != null)
        {
            handMount.OnReloadBoneEvent -= HandleReloadBoneAudio;
        }
    }

    private void HandleReloadBoneAudio(int stage)
    {
        // 1-shaxsda haqiqiy AK74M_New_FPS_Hands kadrlari o'z tovushini chaladi (ikki marta chalinmasligi uchun):
        if (!IsThirdPerson && fpsViewmodel != null) return;
        if (stage == 0) PlayAudio(TacticalAudioBank.GetReloadMagOutClip(WeaponId.AK74M), 0.92f);
        else if (stage == 1) PlayAudio(TacticalAudioBank.GetReloadMagInClip(WeaponId.AK74M), 0.96f);
        else if (stage == 2) PlayAudio(TacticalAudioBank.GetReloadBoltRackClip(WeaponId.AK74M), 0.94f);
    }

    private void EquipDefaultRifle()
    {
        GameObject akPrefab = Resources.Load<GameObject>("Weapons/AK74M_Weapon");
        if (akPrefab == null) return;
        GameObject rifle = Instantiate(akPrefab);
        rifle.name = "MainSoldier_AK74M";
        SciFiWeapon sw = rifle.GetComponent<SciFiWeapon>();
        if (sw != null) sw.enabled = false;
        handMount.EquipWeapon(rifle.transform);
        BindMuzzle(rifle.transform);
    }

    private void BindMuzzle(Transform weaponTr)
    {
        if (weaponTr == null) return;
        muzzlePoint = weaponTr.Find("MuzzlePoint");
        if (muzzlePoint != null && muzzleLight == null)
        {
            GameObject fl = new GameObject("SoldierMuzzleLight");
            fl.transform.SetParent(muzzlePoint, false);
            muzzleLight = fl.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(1.0f, 0.78f, 0.36f);
            muzzleLight.range = 6f;
            muzzleLight.intensity = 6f;
            muzzleLight.enabled = false;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            bool unlock = Cursor.lockState == CursorLockMode.Locked;
            Cursor.lockState = unlock ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlock;
        }
        if (rigDriver != null && kb != null && kb.kKey.wasPressedThisFrame)
        {
            rigDriver.manualPoseEditMode = !rigDriver.manualPoseEditMode;
            if (rigDriver.manualPoseEditMode && !IsThirdPerson)
            {
                IsThirdPerson = true;
                camPosInitialized = false;
                ApplyPerspectiveVisibility();
            }
            Cursor.lockState = rigDriver.manualPoseEditMode ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = rigDriver.manualPoseEditMode;
        }

        if (Cursor.lockState != CursorLockMode.Locked && (rigDriver == null || !rigDriver.manualPoseEditMode) && mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return;
        }

        if (muzzleFlashTimer > 0f)
        {
            muzzleFlashTimer -= dt;
            if (muzzleFlashTimer <= 0f && muzzleLight != null) muzzleLight.enabled = false;
        }

        frameMouseDelta = Vector2.zero;
        if (Cursor.lockState == CursorLockMode.Locked && mouse != null)
        {
            frameMouseDelta = mouse.delta.ReadValue();
            yaw += frameMouseDelta.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - frameMouseDelta.y * mouseSensitivity, minPitch, maxPitch);
        }

        yawTurnSpeed = Mathf.DeltaAngle(prevYaw, yaw) / Mathf.Max(0.001f, dt);
        prevYaw = yaw;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (kb != null && kb.vKey.wasPressedThisFrame)
        {
            IsThirdPerson = !IsThirdPerson;
            camPosInitialized = false;
            ApplyPerspectiveVisibility();
        }

        if (kb != null && kb.capsLockKey.wasPressedThisFrame)
        {
            isWalkToggle = !isWalkToggle;
        }

        if (kb != null && (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame))
        {
            isCrouching = !isCrouching;
            cc.height = isCrouching ? 1.25f : 1.80f;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
        }

        bool weaponEquipped = rigDriver != null
            ? rigDriver.IsWeaponEquipped
            : (handMount == null || handMount.IsWeaponEquipped);
        isAiming = mouse != null && mouse.rightButton.isPressed && weaponEquipped;

        // Silliq tezlanishli harakat (WASD + Alt sekin yurish + Shift sprint + C o'tirish + Space sakrash):
        float inX = 0f;
        float inZ = 0f;
        if (kb != null)
        {
            if (kb.dKey.isPressed) inX += 1f;
            if (kb.aKey.isPressed) inX -= 1f;
            if (kb.wKey.isPressed) inZ += 1f;
            if (kb.sKey.isPressed) inZ -= 1f;
        }
        Vector2 moveInput = new Vector2(inX, inZ);
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

        bool sprinting = kb != null && kb.leftShiftKey.isPressed && moveInput.y > 0.45f && Mathf.Abs(moveInput.x) < 0.55f
                         && !isCrouching && !isAiming && !isReloading;
        bool walkingSlow = isWalkToggle || (kb != null && kb.leftAltKey.isPressed);
        float speedTarget = isCrouching
            ? crouchSpeed
            : (sprinting ? sprintSpeed : (isAiming || walkingSlow ? walkSpeed : runSpeed));

        Vector3 wishDir = transform.right * moveInput.x + transform.forward * moveInput.y;
        Vector3 targetHorizVel = wishDir * speedTarget;
        horizVelocity = Vector3.MoveTowards(horizVelocity, targetHorizVel, moveAcceleration * dt);

        bool grounded = cc.isGrounded;
        if (grounded && verticalVel < 0f) verticalVel = -2.5f;
        if (grounded && kb != null && kb.spaceKey.wasPressedThisFrame)
        {
            if (isCrouching)
            {
                isCrouching = false;
                cc.height = 1.80f;
                cc.center = new Vector3(0f, 0.90f, 0f);
            }
            verticalVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
            if (animator != null) animator.SetTrigger(JumpHash);
            PlayAudio(TacticalAudioBank.GetJumpTakeoffClip(), 0.72f);
        }
        verticalVel += gravity * dt;

        Vector3 frameMove = horizVelocity;
        frameMove.y = verticalVel;
        cc.Move(frameMove * dt);

        // Haqiqiy tezlikka 1:1 bog'langan Animator BlendTree (oyoq sirpanishi yo'q!):
        Vector3 localVel = transform.InverseTransformDirection(horizVelocity);
        float horizSpeed = new Vector2(horizVelocity.x, horizVelocity.z).magnitude;

        float animMoveX;
        float animMoveZ;
        if (isCrouching)
        {
            animMoveX = Mathf.Clamp(localVel.x / Mathf.Max(0.1f, crouchSpeed), -1f, 1f);
            animMoveZ = Mathf.Clamp(localVel.z / Mathf.Max(0.1f, crouchSpeed), -1f, 1f);
        }
        else if (horizSpeed <= walkSpeed + 0.05f)
        {
            float scale = 0.50f / Mathf.Max(0.1f, walkSpeed);
            animMoveX = localVel.x * scale;
            animMoveZ = localVel.z * scale;
        }
        else if (horizSpeed <= runSpeed + 0.1f)
        {
            float t = Mathf.InverseLerp(walkSpeed, runSpeed, horizSpeed);
            float mag = Mathf.Lerp(0.50f, 1.0f, t);
            Vector2 dir = new Vector2(localVel.x, localVel.z).normalized;
            animMoveX = dir.x * mag;
            animMoveZ = dir.y * mag;
        }
        else
        {
            float t = Mathf.InverseLerp(runSpeed, sprintSpeed, horizSpeed);
            float mag = Mathf.Lerp(1.0f, 1.75f, t);
            Vector2 dir = new Vector2(localVel.x, localVel.z).normalized;
            animMoveX = dir.x * mag;
            animMoveZ = dir.y * mag;
        }

        if (enterCarTimer > 0f)
        {
            enterCarTimer -= dt;
            if (enterCarTimer <= 0f && animator != null) animator.SetBool(IsEnteringCarHash, false);
        }

        if (animator != null)
        {
            animator.SetFloat(MoveXHash, animMoveX, 0.13f, dt);
            animator.SetFloat(MoveZHash, animMoveZ, 0.13f, dt);
            animator.SetFloat(SpeedHash, horizSpeed, 0.10f, dt);
            animator.SetFloat(VerticalVelHash, verticalVel);
            animator.SetBool(IsGroundedHash, cc.isGrounded);
            animator.SetBool(IsCrouchingHash, isCrouching);
            animator.SetBool(IsAimingHash, isAiming);

            bool fastSpinInPlace = horizSpeed < 0.20f && !isCrouching && !isAiming && cc.isGrounded;
            animator.SetBool(TurnLeftHash, fastSpinInPlace && yawTurnSpeed < -135f);
            animator.SetBool(TurnRightHash, fastSpinInPlace && yawTurnSpeed > 135f);
        }

        // Qadam tovushlari:
        if (cc.isGrounded && horizSpeed > 0.65f)
        {
            float stepInterval = sprinting ? 0.30f : (isCrouching ? 0.56f : (horizSpeed < 2.6f ? 0.48f : 0.38f));
            footstepTimer -= dt;
            if (footstepTimer <= 0f)
            {
                footstepTimer = stepInterval;
                footstepIdx = (footstepIdx + 1) & 3;
                PlayAudio(TacticalAudioBank.GetFootstepClip(footstepIdx), isCrouching ? 0.28f : (sprinting ? 0.62f : 0.46f));
            }
        }
        else
        {
            footstepTimer = 0.08f;
        }

        // Joriy kadrdagi aniq kamera ko'z nuqtasi va nishon yo'nalishini hisoblab Animation Rigging'ga 0-kadr kechikishsiz uzatish:
        latestLookRot = Quaternion.Euler(pitch, yaw, 0f);
        latestFpsEyePos = ComputeFpsEyeWorldPos();

        if (playerCamera != null)
        {
            Vector3 aimOrigin = !IsThirdPerson ? latestFpsEyePos : playerCamera.transform.position;
            Vector3 aimFwd = !IsThirdPerson ? (latestLookRot * Vector3.forward) : playerCamera.transform.forward;
            Vector3 aimWorld = aimOrigin + aimFwd * 30f;

            if (rigDriver != null)
            {
                rigDriver.IsAiming = isAiming;
                rigDriver.IsCrouching = isCrouching;
                rigDriver.IsFirstPerson = !IsThirdPerson;
                rigDriver.AimPitchDeg = pitch;
                rigDriver.FpsCameraPos = latestFpsEyePos;
                rigDriver.FpsCameraRot = latestLookRot;
                rigDriver.HasFpsCameraFrame = true;
                rigDriver.AimWorldPos = aimWorld;
                rigDriver.TickRigNow(dt);
            }
            else if (handMount != null)
            {
                handMount.EnableUpperBodyAimLookAt = true;
                handMount.IsAimingStance = isAiming;
                handMount.AimLookAtWorldPos = aimWorld;
            }
        }

        HandleCombatActions(dt, kb, mouse);
        UpdateFpsViewmodel(dt, horizSpeed > 0.35f && cc.isGrounded, sprinting && cc.isGrounded);
    }

    private void UpdateFpsViewmodel(float dt, bool isMoving, bool isSprinting)
    {
        if (fpsViewmodel == null || fpsViewmodelPivot == null) return;

        bool weaponEquipped = rigDriver != null
            ? rigDriver.IsWeaponEquipped
            : (handMount == null || handMount.IsWeaponEquipped);

        fpsRecoilKick = Mathf.MoveTowards(fpsRecoilKick, 0f, 11f * dt);
        float targetAds = (!IsThirdPerson && isAiming && !isReloading && weaponEquipped) ? 1f : 0f;
        fpsAdsBlend = Mathf.MoveTowards(fpsAdsBlend, targetAds, 11f * dt);

        if (fpsViewmodel.animator != null)
        {
            bool animMove = isMoving && !isReloading && fpsAdsBlend < 0.5f;
            bool animSprint = isSprinting && !isReloading && fpsAdsBlend < 0.25f;
            if (fpsViewmodel.hasWalkAnim && animMove != lastFpsMoving)
            {
                lastFpsMoving = animMove;
                fpsViewmodel.animator.SetBool(FpsIsMovingHash, animMove);
            }
            if (fpsViewmodel.hasRunAnim && animSprint != lastFpsSprinting)
            {
                lastFpsSprinting = animSprint;
                fpsViewmodel.animator.SetBool(FpsIsSprintingHash, animSprint);
            }
        }

        Vector3 basePos = Vector3.Lerp(fpsViewmodel.hipLocalPos, fpsViewmodel.adsLocalPos, Mathf.SmoothStep(0f, 1f, fpsAdsBlend));
        Quaternion baseRot = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(fpsViewmodel.adsLocalEuler), Mathf.SmoothStep(0f, 1f, fpsAdsBlend));

        if (isSprinting && !isReloading && fpsAdsBlend < 0.2f)
        {
            basePos = Vector3.Lerp(basePos, fpsViewmodel.sprintLocalPos, 0.85f);
            baseRot = Quaternion.Slerp(baseRot, Quaternion.Euler(fpsViewmodel.sprintLocalEuler), 0.85f);
        }

        // Yengil yurish tebranishi va sichqoncha inertsiyasi (ADS'da 85% kamayadi, temir nishon barqaror turadi!):
        float bobScale = (1f - fpsAdsBlend * 0.85f) * (isMoving ? (isSprinting ? 1.4f : 0.85f) : 0.15f);
        fpsBobTimer += dt * (isSprinting ? 11f : (isMoving ? 7.5f : 1.8f));
        Vector3 bob = new Vector3(
            Mathf.Cos(fpsBobTimer) * 0.005f,
            Mathf.Abs(Mathf.Sin(fpsBobTimer)) * -0.006f,
            0f) * bobScale;

        Vector3 targetSway = new Vector3(
            Mathf.Clamp(-frameMouseDelta.y * 0.10f, -2.5f, 2.5f),
            Mathf.Clamp(frameMouseDelta.x * 0.10f, -3.0f, 3.0f),
            Mathf.Clamp(-frameMouseDelta.x * 0.14f, -3.5f, 3.5f)) * (1f - fpsAdsBlend * 0.78f);
        fpsSwayEuler = Vector3.Lerp(fpsSwayEuler, targetSway, Mathf.Clamp01(dt * 12f));

        Vector3 recoilPos = new Vector3(0f, 0.004f, -0.026f) * fpsRecoilKick * (1f - fpsAdsBlend * 0.35f);
        Quaternion recoilRot = Quaternion.Euler(-2.4f * fpsRecoilKick, 0f, 0f);

        fpsViewmodelPivot.localPosition = Vector3.Lerp(fpsViewmodelPivot.localPosition, basePos + bob + recoilPos, Mathf.Clamp01(dt * 18f));
        fpsViewmodelPivot.localRotation = Quaternion.Slerp(fpsViewmodelPivot.localRotation, baseRot * Quaternion.Euler(fpsSwayEuler) * recoilRot, Mathf.Clamp01(dt * 18f));
    }

    private void HandleCombatActions(float dt, Keyboard kb, Mouse mouse)
    {
        bool weaponEquipped = rigDriver != null
            ? rigDriver.IsWeaponEquipped
            : (handMount == null || handMount.IsWeaponEquipped);

        if (isReloading)
        {
            reloadElapsed += dt;
            float reloadProgress = Mathf.Clamp01(reloadElapsed / Mathf.Max(0.2f, activeReloadDuration));

            // 1-shaxs haqiqiy AK-74M o'qlash kadrlari bilan 1:1 sinxron 3 bosqichli ovoz (MagOut / MagIn / BoltRack):
            if (!IsThirdPerson && fpsViewmodel != null)
            {
                if (!fpsPlayedMagOut && reloadProgress >= 0.18f)
                {
                    fpsPlayedMagOut = true;
                    PlayAudio(TacticalAudioBank.GetReloadMagOutClip(WeaponId.AK74M), 0.90f);
                }
                if (!fpsPlayedMagIn && reloadProgress >= 0.56f)
                {
                    fpsPlayedMagIn = true;
                    PlayAudio(TacticalAudioBank.GetReloadMagInClip(WeaponId.AK74M), 0.96f);
                }
                if (reloadIsEmpty && !fpsPlayedBoltRack && reloadProgress >= 0.78f)
                {
                    fpsPlayedBoltRack = true;
                    PlayAudio(TacticalAudioBank.GetReloadBoltRackClip(WeaponId.AK74M), 0.94f);
                }
            }

            bool layerReloadActive = rigDriver != null
                ? rigDriver.IsReloadAnimPlaying
                : (handMount != null && handMount.IsUpperBodyReloadActive);
            if (layerReloadActive) sawUpperReloadState = true;

            if (rigDriver == null && handMount != null && !layerReloadActive)
            {
                handMount.SetReloadState(true, reloadProgress);
            }

            bool useFpsDuration = !IsThirdPerson && fpsViewmodel != null;
            bool finished = useFpsDuration
                ? (reloadElapsed >= activeReloadDuration)
                : ((sawUpperReloadState && !layerReloadActive && reloadElapsed > 0.45f) || reloadElapsed >= activeReloadDuration + 0.35f);

            if (finished)
            {
                isReloading = false;
                sawUpperReloadState = false;
                int need = magSize - currentAmmo;
                int take = Mathf.Min(need, reserveAmmo);
                currentAmmo += take;
                reserveAmmo -= take;
                if (autoRefillReserveInWorkshop && reserveAmmo < magSize)
                {
                    reserveAmmo = magSize * 5;
                }
                if (rigDriver == null) handMount?.SetReloadState(false, 0f);
            }
        }

        if (kb != null)
        {
            // [R] — Haqiqiy Mixamo suyakli o'qlash (Reload + chap qo'lga magazin ulanadi):
            if (kb.rKey.wasPressedThisFrame && !isReloading && currentAmmo < magSize && reserveAmmo > 0 && weaponEquipped)
            {
                StartReload();
            }

            // [G] — Granata uloqtirish:
            if (kb.gKey.wasPressedThisFrame && animator != null)
            {
                animator.SetTrigger(ThrowGrenadeHash);
            }

            // [F] — Yaqindan zarba (Rifle Punch):
            if (kb.fKey.wasPressedThisFrame && animator != null)
            {
                animator.SetTrigger(MeleeHash);
                PlayAudio(TacticalAudioBank.GetKnifeStabClip(), 0.9f);
            }

            // [1] — Qurolni yelkaga osish / qo'lga olish:
            if (kb.digit1Key.wasPressedThisFrame && (rigDriver != null || handMount != null))
            {
                bool nextEquip = !weaponEquipped;
                if (rigDriver != null) rigDriver.SetEquippedState(nextEquip);
                else handMount.SetWeaponEquipped(nextEquip);
                if (animator != null) animator.SetTrigger(nextEquip ? EquipHash : HolsterHash);
                ApplyPerspectiveVisibility();
                if (nextEquip && fpsViewmodel != null && fpsViewmodel.animator != null && fpsViewmodel.hasDrawAnim && fpsViewmodel.animator.HasState(0, FpsTakeHash))
                {
                    fpsViewmodel.animator.CrossFadeInFixedTime(FpsTakeHash, 0.04f, 0, 0f);
                }
            }

            // [H] — O'q tegish silkinishi sinovi:
            if (kb.hKey.wasPressedThisFrame && animator != null)
            {
                animator.SetTrigger(HitReactHash);
            }

            // [T] — Mashinaga chiqish animatsiyasi sinovi:
            if (kb.tKey.wasPressedThisFrame && animator != null)
            {
                enterCarTimer = 2.2f;
                animator.SetBool(IsEnteringCarHash, true);
            }
        }

        bool wantsFire = mouse != null && mouse.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked;
        if (wantsFire && !isReloading && Time.time >= nextFireTime && weaponEquipped)
        {
            if (currentAmmo > 0)
            {
                FireShot();
            }
            else if (reserveAmmo > 0)
            {
                StartReload();
            }
        }
    }

    private void StartReload()
    {
        isReloading = true;
        sawUpperReloadState = false;
        reloadElapsed = 0f;
        reloadIsEmpty = currentAmmo <= 0;
        fpsPlayedMagOut = false;
        fpsPlayedMagIn = false;
        fpsPlayedBoltRack = false;

        if (fpsViewmodel != null)
        {
            bool useEmptyClip = reloadIsEmpty && fpsViewmodel.hasEmptyReload;
            activeReloadDuration = useEmptyClip
                ? Mathf.Max(0.5f, fpsViewmodel.reloadEmptyDuration)
                : Mathf.Max(0.5f, fpsViewmodel.reloadDuration);

            if (fpsViewmodel.animator != null)
            {
                int targetHash = useEmptyClip ? FpsReloadEmptyHash : FpsReloadHash;
                if (fpsViewmodel.animator.HasState(0, targetHash))
                    fpsViewmodel.animator.CrossFadeInFixedTime(targetHash, 0.06f, 0, 0f);
                else if (fpsViewmodel.animator.HasState(0, FpsReloadHash))
                    fpsViewmodel.animator.CrossFadeInFixedTime(FpsReloadHash, 0.06f, 0, 0f);
                else
                    fpsViewmodel.animator.SetTrigger(useEmptyClip ? FpsReloadEmptyHash : FpsReloadHash);
            }
        }
        else
        {
            activeReloadDuration = reloadFallbackDuration;
        }

        // 3-shaxs askar ham aynan shu lahzada sinxron o'qlashni boshlaydi:
        if (animator != null) animator.SetTrigger(ReloadHash);
        if (IsThirdPerson && (animator == null || animator.layerCount <= 1))
        {
            PlayAudio(TacticalAudioBank.GetRealReloadClip(), 0.92f);
        }
    }

    private void FireShot()
    {
        nextFireTime = Time.time + fireRate;
        currentAmmo = Mathf.Max(0, currentAmmo - 1);

        if (animator != null) animator.SetTrigger(FireHash);
        if (rigDriver != null) rigDriver.TriggerRecoilKick(1.0f);
        else handMount?.TriggerShotKick(1.0f);

        if (fpsViewmodel != null && fpsViewmodel.animator != null)
        {
            fpsRecoilKick = Mathf.Clamp(fpsRecoilKick + 0.9f, 0f, 1.35f);
            if (fpsViewmodel.animator.HasState(0, FpsShootHash))
                fpsViewmodel.animator.CrossFadeInFixedTime(FpsShootHash, 0.015f, 0, 0f);
            else
                fpsViewmodel.animator.SetTrigger(FpsShootHash);
        }

        PlayAudio(TacticalAudioBank.GetWeaponFireClip(WeaponId.AK74M), 0.90f);

        Transform activeMuzzle = (!IsThirdPerson && fpsViewmodel != null && fpsViewmodel.muzzlePoint != null)
            ? fpsViewmodel.muzzlePoint
            : muzzlePoint;

        if (muzzleLight != null)
        {
            if (activeMuzzle != null) muzzleLight.transform.position = activeMuzzle.position;
            muzzleLight.enabled = true;
            muzzleFlashTimer = 0.045f;
        }
        if (activeMuzzle != null)
        {
            TacticalVfxBank.SpawnMuzzleFlash(activeMuzzle, Vector3.zero, Quaternion.identity, !IsThirdPerson ? 0.45f : 0.72f);
        }

        if (playerCamera != null)
        {
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, 180f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                TacticalVfxBank.SpawnBulletImpact(hit.point, hit.normal, false);
            }
        }
    }

    void LateUpdate()
    {
        if (animator != null && animator.transform != transform)
        {
            animator.transform.localPosition = Vector3.zero;
            animator.transform.localRotation = Quaternion.identity;
        }
        UpdateCamera(Time.deltaTime);
    }

    private Vector3 ComputeFpsEyeWorldPos()
    {
        float eyeHeight = isCrouching ? 1.15f : 1.61f;
        return transform.position + new Vector3(0f, eyeHeight, 0f) + transform.rotation * fpsEyeLocalOffset;
    }

    private void UpdateCamera(float dt)
    {
        if (playerCamera == null) return;

        Quaternion lookRot = Quaternion.Euler(pitch, yaw, 0f);
        float targetFov = isAiming ? adsFov : (IsThirdPerson ? tpsFov : fpsFov);
        currentFov = Mathf.Lerp(currentFov, targetFov, Mathf.Clamp01(dt * 12f));
        playerCamera.fieldOfView = currentFov;

        if (!IsThirdPerson)
        {
            // Baked FPS qo'llar yo'q bo'lsa zaxira bosh yashirish:
            if (headBone != null && fpsViewmodel == null)
            {
                headBone.localScale = new Vector3(0.001f, 0.001f, 0.001f);
            }

            playerCamera.transform.position = latestFpsEyePos;
            playerCamera.transform.rotation = latestLookRot;
            return;
        }

        if (headBone != null && headBone.localScale.x < 0.5f)
        {
            headBone.localScale = Vector3.one;
        }

        // 3-shaxs (TPS): yelka ustidan silliq kamera + devor himoyasi:
        Vector3 pivot = transform.position + tpsPivotOffset - new Vector3(0f, isCrouching ? 0.42f : 0f, 0f);
        Vector3 desiredOffset = isAiming ? tpsAdsShoulderOffset : tpsShoulderOffset;
        Vector3 desiredWorldPos = pivot + lookRot * desiredOffset;
        Vector3 toCam = desiredWorldPos - pivot;
        float dist = toCam.magnitude;
        if (dist > 0.05f && Physics.SphereCast(pivot, 0.18f, toCam / dist, out RaycastHit hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            desiredWorldPos = pivot + (toCam / dist) * Mathf.Max(0.45f, hit.distance - 0.12f);
        }

        if (!camPosInitialized)
        {
            smoothedCamPos = desiredWorldPos;
            camPosInitialized = true;
        }
        else
        {
            smoothedCamPos = Vector3.Lerp(smoothedCamPos, desiredWorldPos, Mathf.Clamp01(dt * 20f));
        }

        playerCamera.transform.position = smoothedCamPos;
        playerCamera.transform.rotation = lookRot;
    }

    private void PlayAudio(AudioClip clip, float vol)
    {
        if (weaponAudio != null && clip != null) weaponAudio.PlayOneShot(clip, vol);
    }

    void OnGUI()
    {
        if (uiTex == null)
        {
            uiTex = new Texture2D(1, 1);
            uiTex.SetPixel(0, 0, Color.white);
            uiTex.Apply();
        }
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = new Color(0.24f, 0.94f, 1.0f);
            panelLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Normal };
            panelLabelStyle.normal.textColor = new Color(0.92f, 0.95f, 0.98f);
            ammoStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            ammoStyle.normal.textColor = Color.white;
        }

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        // 1-shaxs ADS paytida haqiqiy AK-74M temir nishoni ko'rinishi uchun katta oq pritselni yashiramiz:
        bool hideHipCrosshair = !IsThirdPerson && ((fpsViewmodel != null && fpsAdsBlend > 0.55f) || (fpsViewmodel == null && rigDriver != null && rigDriver.AdsBlend > 0.65f));
        if (!hideHipCrosshair)
        {
            float gap = isAiming ? 4f : 8f;
            GUI.color = new Color(1f, 1f, 1f, 0.88f);
            GUI.DrawTexture(new Rect(cx - gap - 8f, cy - 1f, 8f, 2f), uiTex);
            GUI.DrawTexture(new Rect(cx + gap, cy - 1f, 8f, 2f), uiTex);
            GUI.DrawTexture(new Rect(cx - 1f, cy - gap - 8f, 2f, 8f), uiTex);
            GUI.DrawTexture(new Rect(cx - 1f, cy + gap, 2f, 8f), uiTex);
        }

        const float px = 16f;
        const float py = 16f;
        const float pw = 360f;
        const float ph = 216f;
        GUI.color = new Color(0.03f, 0.06f, 0.10f, 0.82f);
        GUI.DrawTexture(new Rect(px, py, pw, ph), uiTex);
        GUI.color = new Color(0.24f, 0.92f, 1.0f, 0.9f);
        GUI.DrawTexture(new Rect(px, py, pw, 2.5f), uiTex);
        GUI.color = Color.white;

        string camMode = IsThirdPerson ? "3-SHAXS (TPS)" : "1-SHAXS (FPS)";
        string rigMode = rigDriver != null
            ? (rigDriver.manualPoseEditMode ? "QO'LDA POZA SOZLASH (Scene W/E)" : "Animation Rigging FAOL")
            : "Oddiy IK";
        string upperState = "Empty";
        if (animator != null && animator.layerCount > 1)
        {
            AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(1);
            if (clips != null && clips.Length > 0 && clips[0].clip != null) upperState = clips[0].clip.name;
        }

        GUI.Label(new Rect(px + 10f, py + 8f, pw - 20f, 20f), $"PERSONAJ USTAXONASI  •  {camMode}", titleStyle);
        GUI.Label(new Rect(px + 10f, py + 32f, pw - 20f, 176f),
            "[V]  1-shaxs ↔ 3-shaxs almashtirish\n" +
            "[WASD] Yugurish | [Alt / CapsLock] Sekin yurish | [Shift] Sprint\n" +
            "[C / Ctrl] O'tirish | [Space] Sakrash | [O'ng tugma] ADS\n" +
            "[Chap tugma] Otish | [R] Suyakli O'qlash (magazin chap qo'lda!)\n" +
            "[1] Qurol olish/osish | [G] Granata | [F] Zarba | [H] O'q | [T] Mashina\n" +
            $"[K] Qo'lda IK sozlash (Scene W/E)  •  {rigMode}\n" +
            $"Faol UpperBody klip: {upperState}",
            panelLabelStyle);

        GUI.color = new Color(0.03f, 0.06f, 0.10f, 0.82f);
        GUI.DrawTexture(new Rect(Screen.width - 178f, Screen.height - 54f, 160f, 38f), uiTex);
        GUI.color = Color.white;
        GUI.Label(new Rect(Screen.width - 170f, Screen.height - 52f, 142f, 34f),
            isReloading ? "O'QLASH..." : $"{currentAmmo} / {reserveAmmo}",
            ammoStyle);
    }
}
