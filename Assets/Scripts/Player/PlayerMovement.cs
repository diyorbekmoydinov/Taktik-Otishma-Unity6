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
    public float walkSpeed = 6.0f;
    public float sprintSpeed = 10.5f;
    public float crouchSpeed = 3.2f;
    public float groundAccel = 22.0f;
    public float airAccel = 8.0f;
    public float jumpHeight = 1.6f;
    public float gravity = -20.0f;

    [Header("Cho'kkalash (Crouch)")]
    public float standHeight = 1.8f;
    public float crouchHeight = 1.05f;
    public float standCamY = 1.62f;
    public float crouchCamY = 0.92f;

    [Header("Kamera va Qadam Effekti")]
    public Transform cameraTransform;
    public bool useExternalCameraRig;
    public float mouseSensitivity = 0.14f;
    public float bobFrequency = 9.5f;
    public float bobAmplitude = 0.032f;
    public bool enableFootsteps = true;

    public bool IsMoving { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsGrounded => controller != null && controller.isGrounded;
    public float CurrentSpeed { get; private set; }
    public float LookPitch => CameraPitch;
    public Vector2 BobOffset => new Vector2(BobOffsetX, BobOffsetY);
    public bool ExternalCameraControl
    {
        get => useExternalCameraRig;
        set => useExternalCameraRig = value;
    }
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

    private static AudioClip generatedStepClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        generatedStepClip = null;
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.height = standHeight;
        controller.center = new Vector3(0f, standHeight * 0.5f, 0f);
        CurrentCamY = standCamY;

        if (enableFootsteps)
        {
            footstepAudio = GetComponent<AudioSource>();
            if (footstepAudio == null) footstepAudio = gameObject.AddComponent<AudioSource>();
            footstepAudio.playOnAwake = false;
            footstepAudio.spatialBlend = 0f;
            footstepAudio.volume = 0.22f;
        }
    }

    void Start()
    {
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

        HandleCursorLock(kb, mouse);
        HandleLook(mouse);
        HandleMove(kb);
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

        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
        transform.Rotate(Vector3.up * delta.x);
        CameraPitch = Mathf.Clamp(CameraPitch - delta.y, -75f, 80f);

        if (!useExternalCameraRig && cameraTransform != null)
        {
            cameraTransform.localRotation = Quaternion.Euler(CameraPitch, 0f, 0f);
        }
    }

    private void HandleMove(Keyboard kb)
    {
        bool grounded = controller.isGrounded;
        if (grounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }

        bool wantCrouch = kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed);
        UpdateCrouchState(wantCrouch);

        float moveX = 0f;
        float moveZ = 0f;
        if (kb != null)
        {
            if (kb.dKey.isPressed) moveX += 1f;
            if (kb.aKey.isPressed) moveX -= 1f;
            if (kb.wKey.isPressed) moveZ += 1f;
            if (kb.sKey.isPressed) moveZ -= 1f;
        }

        Vector3 moveDir = transform.right * moveX + transform.forward * moveZ;
        if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

        IsSprinting = !IsCrouching && kb != null && kb.leftShiftKey.isPressed && moveZ > 0.1f && moveDir.sqrMagnitude > 0.01f;
        float targetSpeed = IsCrouching ? crouchSpeed : (IsSprinting ? sprintSpeed : walkSpeed);

        float accel = grounded ? groundAccel : airAccel;
        horizontalVel = Vector3.MoveTowards(horizontalVel, moveDir * targetSpeed, accel * Time.deltaTime);
        CurrentSpeed = horizontalVel.magnitude;
        IsMoving = CurrentSpeed > 0.25f && grounded;

        if (!IsCrouching && grounded && kb != null && kb.spaceKey.wasPressedThisFrame)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        velocity.y += gravity * Time.deltaTime;
        controller.Move((horizontalVel + velocity) * Time.deltaTime);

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
            float speedScale = IsSprinting ? 1.38f : (IsCrouching ? 0.65f : 1.0f);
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
        if (footstepAudio == null) return;
        footstepAudio.pitch = Random.Range(0.9f, 1.1f);
        footstepAudio.PlayOneShot(GetOrCreateFootstepClip());
    }

    private static AudioClip GetOrCreateFootstepClip()
    {
        if (generatedStepClip != null) return generatedStepClip;

        const int sampleRate = 22050;
        const float duration = 0.055f;
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];

        float phase = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)samples;
            float freq = Mathf.Lerp(150f, 65f, t);
            phase += (freq * Mathf.PI * 2f) / sampleRate;
            float env = (1f - t) * (1f - t);
            data[i] = Mathf.Sin(phase) * env * 0.45f;
        }

        generatedStepClip = AudioClip.Create("SciFiFootstepSynth", samples, 1, sampleRate, false);
        generatedStepClip.SetData(data, 0);
        return generatedStepClip;
    }
}
