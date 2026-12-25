using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gamepad (Xbox / DualShock) qo'llab-quvvatlash — MERGE tamoyili: klaviatura+sichqoncha
/// o'zgarishsiz qoladi, gamepad faqat qo'shimcha manba sifatida qo'shiladi (Zero-GC, kadr-keshi).
///
/// CoD standart xarita:
/// - Chap stik: harakat | O'ng stik: kamera
/// - RT: o'q otish | LT: ADS (nishangash)
/// - A: Sakrash | B: Cho'kkalash/Slayd | L3 (chap stik bosish): Sprint
/// - X: tez bosish = Reload | ushlab turish (0.45s) = Interact [E]
/// - Y yoki DPad-o'ng: keyingi qurol | DPad-chap: oldingi qurol
/// - RB: Frag | LB: Flashbang | DPad-yuqori: Smoke | DPad-past: Qurolni tashlash
/// - Start: Pauza
/// </summary>
public static class GamepadInput
{
    public static bool Connected { get { EnsureFresh(); return connected; } }
    public static Vector2 Move { get { EnsureFresh(); return move; } }
    public static Vector2 Look { get { EnsureFresh(); return look; } }
    public static bool FireHeld { get { EnsureFresh(); return fireHeld; } }
    public static bool FirePressed { get { EnsureFresh(); return firePressed; } }
    public static bool AimHeld { get { EnsureFresh(); return aimHeld; } }
    public static bool JumpPressed { get { EnsureFresh(); return jumpPressed; } }
    public static bool CrouchPressed { get { EnsureFresh(); return crouchPressed; } }
    public static bool CrouchHeld { get { EnsureFresh(); return crouchHeld; } }
    public static bool SprintHeld { get { EnsureFresh(); return sprintHeld; } }
    public static bool ReloadPressed { get { EnsureFresh(); return reloadPressed; } }
    public static bool InteractPressed { get { EnsureFresh(); return interactPressed; } }
    public static bool SlotNextPressed { get { EnsureFresh(); return slotNextPressed; } }
    public static bool SlotPrevPressed { get { EnsureFresh(); return slotPrevPressed; } }
    public static bool FragPressed { get { EnsureFresh(); return fragPressed; } }
    public static bool FlashPressed { get { EnsureFresh(); return flashPressed; } }
    public static bool SmokePressed { get { EnsureFresh(); return smokePressed; } }
    public static bool DropPressed { get { EnsureFresh(); return dropPressed; } }
    public static bool PausePressed { get { EnsureFresh(); return pausePressed; } }

    private static bool connected;
    private static Vector2 move;
    private static Vector2 look;
    private static bool fireHeld;
    private static bool firePressed;
    private static bool aimHeld;
    private static bool jumpPressed;
    private static bool crouchPressed;
    private static bool crouchHeld;
    private static bool sprintHeld;
    private static bool reloadPressed;
    private static bool interactPressed;
    private static bool slotNextPressed;
    private static bool slotPrevPressed;
    private static bool fragPressed;
    private static bool flashPressed;
    private static bool smokePressed;
    private static bool dropPressed;
    private static bool pausePressed;

    private static int lastFrame = -1;
    private static float xHoldStart = -1f;
    private static bool xInteractFired;

    private static void EnsureFresh()
    {
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
        Refresh();
    }

    private static void Refresh()
    {
        Gamepad pad = Gamepad.current;
        connected = pad != null;

        firePressed = jumpPressed = crouchPressed = reloadPressed = interactPressed = false;
        slotNextPressed = slotPrevPressed = fragPressed = flashPressed = smokePressed = false;
        dropPressed = pausePressed = false;

        if (pad == null)
        {
            move = look = Vector2.zero;
            fireHeld = aimHeld = crouchHeld = sprintHeld = false;
            return;
        }

        move = ApplyRadialDeadzone(pad.leftStick.ReadValue(), 0.18f);
        look = ApplyRadialDeadzone(pad.rightStick.ReadValue(), 0.16f);

        fireHeld = pad.rightTrigger.ReadValue() > 0.35f;
        firePressed = pad.rightTrigger.wasPressedThisFrame;
        aimHeld = pad.leftTrigger.ReadValue() > 0.35f;

        jumpPressed = pad.buttonSouth.wasPressedThisFrame;
        crouchPressed = pad.buttonEast.wasPressedThisFrame;
        crouchHeld = pad.buttonEast.isPressed;
        sprintHeld = pad.leftStickButton.isPressed;

        // X: tez bosish = Reload, 0.45 s ushlab turish = Interact [E]:
        if (pad.buttonWest.wasPressedThisFrame)
        {
            xHoldStart = Time.unscaledTime;
            xInteractFired = false;
        }
        if (pad.buttonWest.isPressed && !xInteractFired && xHoldStart >= 0f && Time.unscaledTime - xHoldStart >= 0.45f)
        {
            interactPressed = true;
            xInteractFired = true;
        }
        if (pad.buttonWest.wasReleasedThisFrame)
        {
            if (!xInteractFired && xHoldStart >= 0f && Time.unscaledTime - xHoldStart < 0.45f)
            {
                reloadPressed = true;
            }
            xHoldStart = -1f;
        }

        slotNextPressed = pad.buttonNorth.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame;
        slotPrevPressed = pad.dpad.left.wasPressedThisFrame;
        fragPressed = pad.rightShoulder.wasPressedThisFrame;
        flashPressed = pad.leftShoulder.wasPressedThisFrame;
        smokePressed = pad.dpad.up.wasPressedThisFrame;
        dropPressed = pad.dpad.down.wasPressedThisFrame;
        pausePressed = pad.startButton.wasPressedThisFrame;
    }

    private static Vector2 ApplyRadialDeadzone(Vector2 v, float deadzone)
    {
        float mag = v.magnitude;
        if (mag <= deadzone) return Vector2.zero;
        float scaled = Mathf.Clamp01((mag - deadzone) / (1f - deadzone));
        return v / mag * scaled;
    }
}
