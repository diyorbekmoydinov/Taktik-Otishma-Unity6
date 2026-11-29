using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sci-Fi FPS Qahramon harakati:
/// - WASD bilan yurish, Shift bilan yugurish, Ctrl/C bilan cho'kkalash, Space bilan sakrash
/// - Sichqoncha bilan silliq aylanish, Esc bilan kursorni bo'shatish
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Harakat sozlamalari")]
    public float walkSpeed = 6.0f;
    public float sprintSpeed = 10.5f;
    public float crouchSpeed = 3.2f;
    public float jumpHeight = 1.6f;
    public float gravity = -20.0f;

    [Header("Cho'kkalash (Crouch)")]
    public float standHeight = 1.8f;
    public float crouchHeight = 1.05f;
    public float standCamY = 0.65f;
    public float crouchCamY = 0.20f;

    [Header("Kamera sozlamalari")]
    public Transform cameraTransform;
    public float mouseSensitivity = 0.14f;

    public bool IsMoving { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsGrounded => controller != null && controller.isGrounded;

    private CharacterController controller;
    private Vector3 velocity;
    private float cameraPitch = 0f;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        HandleCursorLock();
        HandleLook();
        HandleMove();
    }

    private void HandleCursorLock()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void HandleLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        Mouse mouse = Mouse.current;
        if (mouse == null || cameraTransform == null) return;

        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
        transform.Rotate(Vector3.up * delta.x);

        cameraPitch = Mathf.Clamp(cameraPitch - delta.y, -85f, 85f);
        cameraTransform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    private void HandleMove()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (controller.isGrounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }

        bool crouching = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
        float targetHeight = crouching ? crouchHeight : standHeight;
        controller.height = Mathf.Lerp(controller.height, targetHeight, Time.deltaTime * 12f);

        if (cameraTransform != null)
        {
            Vector3 camLocal = cameraTransform.localPosition;
            float targetCamY = crouching ? crouchCamY : standCamY;
            camLocal.y = Mathf.Lerp(camLocal.y, targetCamY, Time.deltaTime * 12f);
            cameraTransform.localPosition = camLocal;
        }

        float moveX = 0f;
        float moveZ = 0f;
        if (kb.dKey.isPressed) moveX += 1f;
        if (kb.aKey.isPressed) moveX -= 1f;
        if (kb.wKey.isPressed) moveZ += 1f;
        if (kb.sKey.isPressed) moveZ -= 1f;

        Vector3 moveDir = (transform.right * moveX + transform.forward * moveZ).normalized;
        IsMoving = moveDir.sqrMagnitude > 0.01f && controller.isGrounded;
        IsSprinting = !crouching && kb.leftShiftKey.isPressed && moveZ > 0.1f;

        float speed = crouching ? crouchSpeed : (IsSprinting ? sprintSpeed : walkSpeed);
        controller.Move(moveDir * speed * Time.deltaTime);

        if (!crouching && kb.spaceKey.wasPressedThisFrame && controller.isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}
