using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Yengil Sci-Fi FPS/TPS Qahramon harakati (Zero-GC Update):
/// - WASD bilan silliq yurish, Shift bilan yugurish, Ctrl/C bilan cho'kkalash, Space bilan sakrash
/// - Sichqoncha bilan aylanish, Esc bilan kursorni bo'shatish, yurganda yengil kamera tebranishi va qadam tovushi
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Harakat sozlamalari")]
    public float walkSpeed = 6.8f;
    public float aimWalkSpeed = 4.3f;
    public float sprintSpeed = 10.4f;
    public float crouchSpeed = 4.2f;
    public float groundAccel = 46.0f;
    public float airAccel = 18.5f;
    public float jumpHeight = 1.65f;
    public float gravity = -24.5f;
    public float freeTurnSpeed = 14.0f;
    public float aimTurnSpeed = 20.0f;
    public float combatAimHoldTime = 0.55f;
    public WeaponHandMount weaponMount;
    public FpsWeaponController fpsWeapon;

    [Header("Cho'kkalash (Crouch)")]
    public float standHeight = 1.8f;
    public float crouchHeight = 1.05f;
    public float standCamY = 1.62f;
    public float crouchCamY = 0.92f;

    [Header("Kamera va Qadam Effekti")]
    public Transform cameraTransform;
    public bool useExternalCameraRig;
    public float mouseSensitivity = 0.14f;
    public float bobFrequency = 7.6f;
    public float bobAmplitude = 0.032f;
    public bool enableFootsteps = true;
    public bool enableJumpLandAudio = true;

    public bool IsMoving { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsTacSprinting { get; private set; }
    public bool IsSliding { get; private set; }
    public bool IsCrouching { get; private set; }
    public float CameraRollTilt { get; private set; }
    public bool IsAiming { get; private set; }
    public bool IsCombatStance => IsAiming;
    public bool IsFirstPersonMode { get; set; } = true;
    public bool InputEnabled { get; set; } = true;
    public bool ManageCursorLock { get; set; } = true;
    public float SpeedMultiplier { get; set; } = 1.0f;
    public bool IsGrounded => controller != null && controller.isGrounded;
    public float CurrentSpeed { get; private set; }
    public float LocalMoveX { get; private set; }
    public float LocalMoveZ { get; private set; }
    public float VerticalVelocity => velocity.y;
    public float LastJumpTime { get; private set; } = -10f;
    public float LookPitch => CameraPitch;
    public Vector2 BobOffset => new Vector2(BobOffsetX, BobOffsetY);
    public bool ExternalCameraControl
    {
        get => useExternalCameraRig;
        set => useExternalCameraRig = value;
    }
    public float CameraYaw { get; private set; }
    public float CameraPitch { get; private set; }
    public float CurrentCamY { get; private set; }
    public float BobOffsetX { get; private set; }
    public float BobOffsetY { get; private set; }

    private CharacterController controller;
    private AudioSource footstepAudio;
    private Vector3 horizontalVel;
    private Vector3 velocity;
    private float bobTimer;
    private float prevBobSin;
    private float lastShiftTapTime = -10f;
    private bool tacSprintArmed;
    private float slideTimer;
    private Vector3 slideDir;
    private bool jumpRequestedFromSlide;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private float combatHoldTimer;
    private bool wasGrounded = true;
    private float preLandVelY;
    private int stepVariant;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.height = standHeight;
        controller.center = new Vector3(0f, standHeight * 0.5f, 0f);
        CurrentCamY = standCamY;
        CameraYaw = transform.eulerAngles.y;

        if (enableFootsteps || enableJumpLandAudio)
        {
            footstepAudio = GetComponent<AudioSource>();
            if (footstepAudio == null) footstepAudio = gameObject.AddComponent<AudioSource>();
            footstepAudio.playOnAwake = false;
            footstepAudio.spatialBlend = 0f;
            footstepAudio.volume = 1.0f;
        }
    }

    void Start()
    {
        if (weaponMount == null)
        {
            weaponMount = GetComponentInChildren<WeaponHandMount>();
        }

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (!useExternalCameraRig && cameraTransform != null)
        {
            Vector3 localPos = cameraTransform.localPosition;
            localPos.y = standCamY;
            cameraTransform.localPosition = localPos;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (ManageCursorLock)
        {
            HandleCursorLock(kb, mouse);
        }

        if (!InputEnabled)
        {
            horizontalVel = Vector3.zero;
            CurrentSpeed = 0f;
            IsMoving = false;
            IsSprinting = false;
            IsAiming = false;
            LocalMoveX = 0f;
            LocalMoveZ = 0f;
            return;
        }

        HandleLook(mouse);
        HandleAimState(mouse);
        HandleMove(kb);
    }

    public void TeleportTo(Vector3 position, float yaw)
    {
        bool wasEnabled = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;

        transform.position = position;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        CameraYaw = yaw;
        CameraPitch = 0f;
        horizontalVel = Vector3.zero;
        velocity = Vector3.zero;
        CurrentSpeed = 0f;
        IsMoving = false;
        IsSprinting = false;
        LocalMoveX = 0f;
        LocalMoveZ = 0f;
        wasGrounded = true;
        preLandVelY = 0f;

        if (controller != null && wasEnabled) controller.enabled = true;
        Physics.SyncTransforms();
    }

    public void SetLookAngles(float yaw, float pitch)
    {
        CameraYaw = yaw;
        CameraPitch = Mathf.Clamp(pitch, -72f, 80f);
        transform.rotation = Quaternion.Euler(0f, CameraYaw, 0f);
    }

    public void MoveStepDuringCutscene(Vector3 worldDelta)
    {
        if (controller != null && controller.enabled)
        {
            controller.Move(worldDelta);
        }
    }

    private void HandleCursorLock(Keyboard kb, Mouse mouse)
    {
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void HandleLook(Mouse mouse)
    {
        if (Cursor.lockState != CursorLockMode.Locked || mouse == null) return;

        Vector2 delta = mouse.delta.ReadValue();
        if (GamepadInput.Connected) delta += GamepadInput.Look * (Time.deltaTime * 850f);
        delta *= mouseSensitivity;
        CameraYaw += delta.x;
        CameraPitch = Mathf.Clamp(CameraPitch - delta.y, -72f, 80f);

        if (!useExternalCameraRig)
        {
            transform.rotation = Quaternion.Euler(0f, CameraYaw, 0f);
            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(CameraPitch, 0f, 0f);
            }
        }
    }

    private void HandleAimState(Mouse mouse)
    {
        bool locked = Cursor.lockState == CursorLockMode.Locked && mouse != null;
        bool rmb = locked && (mouse.rightButton.isPressed || GamepadInput.AimHeld);

        if (IsFirstPersonMode)
        {
            combatHoldTimer = 0f;
            IsAiming = fpsWeapon != null ? fpsWeapon.IsAiming : rmb;
            return;
        }

        bool hasEquippedWeapon = weaponMount == null || weaponMount.IsWeaponEquipped;
        bool lmb = locked && (mouse.leftButton.isPressed || GamepadInput.FireHeld);

        if (hasEquippedWeapon && lmb)
        {
            combatHoldTimer = combatAimHoldTime;
        }
        else
        {
            combatHoldTimer = Mathf.Max(0f, combatHoldTimer - Time.deltaTime);
        }

        IsAiming = hasEquippedWeapon && (rmb || combatHoldTimer > 0f);
    }

    private void HandleMove(Keyboard kb)
    {
        bool grounded = controller.isGrounded;
        if (!wasGrounded && grounded && preLandVelY < -2.2f)
        {
            PlayLandingSound(preLandVelY);
        }

        if (grounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }

        bool wantCrouch = (kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed)) || GamepadInput.CrouchHeld;

        float moveX = 0f;
        float moveZ = 0f;
        if (kb != null)
        {
            if (kb.dKey.isPressed) moveX += 1f;
            if (kb.aKey.isPressed) moveX -= 1f;
            if (kb.wKey.isPressed) moveZ += 1f;
            if (kb.sKey.isPressed) moveZ -= 1f;
        }
        if (GamepadInput.Connected)
        {
            moveX += GamepadInput.Move.x;
            moveZ += GamepadInput.Move.y;
            moveX = Mathf.Clamp(moveX, -1f, 1f);
            moveZ = Mathf.Clamp(moveZ, -1f, 1f);
        }

        Quaternion yawRot = Quaternion.Euler(0f, CameraYaw, 0f);
        Vector3 camForward = yawRot * Vector3.forward;
        Vector3 camRight = yawRot * Vector3.right;
        Vector3 moveDir = camRight * moveX + camForward * moveZ;
        if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

        if (IsFirstPersonMode)
        {
            bool shiftDown = (kb != null && kb.leftShiftKey.isPressed) || GamepadInput.SprintHeld;
            if (kb != null && kb.leftShiftKey.wasPressedThisFrame)
            {
                if (Time.time - lastShiftTapTime <= 0.32f)
                {
                    tacSprintArmed = true;
                }
                lastShiftTapTime = Time.time;
            }
            if (!shiftDown || moveZ <= 0.1f || IsAiming || IsCrouching)
            {
                tacSprintArmed = false;
            }

            IsSprinting = !IsCrouching && !IsSliding && !IsAiming && shiftDown && moveZ > 0.1f && moveDir.sqrMagnitude > 0.01f;
            IsTacSprinting = IsSprinting && tacSprintArmed;

            // Call of Duty / Apex Slide & Slide-Cancel (C yoki LeftCtrl bilan yugurishda sirpanish!):
            bool slideCancelJump = false;
            bool slideTrigger = (kb != null && (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame)) || GamepadInput.CrouchPressed;
            if (!IsSliding && grounded && (IsSprinting || IsTacSprinting) && slideTrigger)
            {
                IsSliding = true;
                slideTimer = 0.68f;
                slideDir = moveDir.sqrMagnitude > 0.01f ? moveDir.normalized : transform.forward;
                IsSprinting = false;
                IsTacSprinting = false;
                PlayLandingSound(-5.2f);
            }
            else if (IsSliding)
            {
                slideTimer -= Time.deltaTime;
                if ((kb != null && kb.spaceKey.wasPressedThisFrame) || GamepadInput.JumpPressed)
                {
                    IsSliding = false;
                    slideCancelJump = true;
                }
                else if (slideTimer <= 0f || slideTrigger)
                {
                    IsSliding = false;
                }
            }

            UpdateCrouchState(wantCrouch || IsSliding);

            float targetRoll = IsSliding ? -8.5f : (-moveX * 2.5f);
            CameraRollTilt = Mathf.Lerp(CameraRollTilt, targetRoll, Time.deltaTime * 14f);
            transform.rotation = yawRot;
            jumpRequestedFromSlide = slideCancelJump;
        }
        else
        {
            UpdateCrouchState(wantCrouch);
            jumpRequestedFromSlide = false;
            IsSprinting = !IsCrouching && !IsAiming && kb != null && kb.leftShiftKey.isPressed && moveDir.sqrMagnitude > 0.01f;
            if (IsAiming)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, yawRot, Time.deltaTime * aimTurnSpeed);
            }
            else if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetBodyRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetBodyRot, Time.deltaTime * freeTurnSpeed);
            }
        }

        float targetSpeed = (IsCrouching ? crouchSpeed : (IsAiming ? aimWalkSpeed : (IsTacSprinting ? sprintSpeed * 1.28f : (IsSprinting ? sprintSpeed : walkSpeed)))) * SpeedMultiplier;

        float accel = grounded ? groundAccel : airAccel;
        if (IsSliding)
        {
            float slideSpeed = Mathf.Lerp(sprintSpeed * 0.85f, 16.2f, Mathf.Clamp01(slideTimer / 0.68f)) * SpeedMultiplier;
            horizontalVel = slideDir * slideSpeed;
        }
        else
        {
            horizontalVel = Vector3.MoveTowards(horizontalVel, moveDir * targetSpeed, accel * Time.deltaTime);
        }
        CurrentSpeed = horizontalVel.magnitude;
        IsMoving = CurrentSpeed > 0.25f && grounded;

        Vector3 localVel = transform.InverseTransformDirection(horizontalVel);
        float normDiv = IsCrouching ? Mathf.Max(0.1f, crouchSpeed) : Mathf.Max(0.1f, walkSpeed);
        LocalMoveX = localVel.x / normDiv;
        LocalMoveZ = localVel.z / normDiv;

        // Coyote-time (0.13s) + Jump-buffer (0.12s): har qanday to'siqdan va sirpanishdan chaqqon sakrash!
        if (grounded) coyoteTimer = 0.13f;
        else coyoteTimer = Mathf.Max(0f, coyoteTimer - Time.deltaTime);

        if ((kb != null && kb.spaceKey.wasPressedThisFrame) || GamepadInput.JumpPressed) jumpBufferTimer = 0.12f;
        else jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - Time.deltaTime);

        if ((!IsCrouching || jumpRequestedFromSlide) && coyoteTimer > 0f && (jumpBufferTimer > 0f || jumpRequestedFromSlide))
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            if (jumpRequestedFromSlide && slideDir.sqrMagnitude > 0.01f)
            {
                horizontalVel = slideDir * (sprintSpeed * 1.22f * SpeedMultiplier);
            }
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            LastJumpTime = Time.time;
            PlayJumpSound();
        }

        velocity.y += gravity * Time.deltaTime;
        controller.Move((horizontalVel + velocity) * Time.deltaTime);

        wasGrounded = controller.isGrounded;
        preLandVelY = wasGrounded ? 0f : velocity.y;

        UpdateCameraBobAndStep(grounded);
    }

    private void UpdateCrouchState(bool wantCrouch)
    {
        bool blockedAbove = false;
        if (IsCrouching && !wantCrouch)
        {
            float castRadius = controller.radius * 0.8f;
            float castDistance = Mathf.Max(0.05f, standHeight - crouchHeight * 0.5f - castRadius + 0.05f);
            Vector3 castOrigin = transform.position + Vector3.up * (crouchHeight * 0.5f);
            if (Physics.SphereCast(castOrigin, castRadius, Vector3.up, out RaycastHit ceilHit, castDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                blockedAbove = ceilHit.collider != controller;
            }
        }

        IsCrouching = wantCrouch || blockedAbove;

        float dt = Time.deltaTime * 12f;
        float targetHeight = IsCrouching ? crouchHeight : standHeight;
        controller.height = Mathf.Lerp(controller.height, targetHeight, dt);
        controller.center = new Vector3(0f, controller.height * 0.5f, 0f);

        float targetCamY = IsCrouching ? crouchCamY : standCamY;
        CurrentCamY = Mathf.Lerp(CurrentCamY, targetCamY, dt);
    }

    private void UpdateCameraBobAndStep(bool grounded)
    {
        if (grounded && CurrentSpeed > 0.4f)
        {
            float speedScale = IsSprinting ? 1.45f : (IsCrouching ? 0.65f : 1.0f);
            bobTimer += Time.deltaTime * bobFrequency * speedScale;

            float currentSin = Mathf.Sin(bobTimer);
            float amp = bobAmplitude * (IsSprinting ? 1.35f : (IsCrouching ? 0.55f : 1.0f));
            BobOffsetX = Mathf.Cos(bobTimer * 0.5f) * amp * 0.65f;
            BobOffsetY = currentSin * amp;

            if (enableFootsteps && prevBobSin > 0f && currentSin <= 0f)
            {
                PlayFootstep();
            }
            prevBobSin = currentSin;
        }
        else
        {
            BobOffsetX = Mathf.Lerp(BobOffsetX, 0f, Time.deltaTime * 10f);
            BobOffsetY = Mathf.Lerp(BobOffsetY, 0f, Time.deltaTime * 10f);
            prevBobSin = 0f;
        }

        if (!useExternalCameraRig && cameraTransform != null)
        {
            Vector3 camLocal = cameraTransform.localPosition;
            camLocal.x = BobOffsetX;
            camLocal.y = CurrentCamY + BobOffsetY;
            cameraTransform.localPosition = camLocal;
        }
    }

    private void PlayFootstep()
    {
        if (footstepAudio == null || !enableFootsteps) return;

        stepVariant = (stepVariant + 1) % 3;
        float vol = IsSprinting ? 0.88f : (IsCrouching ? 0.32f : 0.60f);
        footstepAudio.pitch = IsSprinting
            ? Random.Range(0.98f, 1.12f)
            : (IsCrouching ? Random.Range(0.84f, 0.94f) : Random.Range(0.92f, 1.05f));
        footstepAudio.PlayOneShot(TacticalAudioBank.GetFootstepClip(stepVariant), vol);
    }

    private void PlayJumpSound()
    {
        if (footstepAudio == null || !enableJumpLandAudio) return;
        footstepAudio.pitch = Random.Range(0.95f, 1.06f);
        footstepAudio.PlayOneShot(TacticalAudioBank.GetJumpTakeoffClip(), 0.65f);
    }

    private void PlayLandingSound(float impactVelY)
    {
        if (footstepAudio == null || !enableJumpLandAudio) return;
        float vol = Mathf.Lerp(0.45f, 0.95f, Mathf.Clamp01(Mathf.Abs(impactVelY) / 12f));
        footstepAudio.pitch = Random.Range(0.90f, 1.04f);
        footstepAudio.PlayOneShot(TacticalAudioBank.GetLandImpactClip(), vol);
        footstepAudio.pitch = 0.72f;
        footstepAudio.PlayOneShot(TacticalAudioBank.GetFootstepClip(0), vol * 0.75f);
    }
}
