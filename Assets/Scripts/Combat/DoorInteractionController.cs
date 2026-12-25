using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// [E] tugmasi bilan eng yaqin harbiy xona eshigini ochish/yopish boshqaruvchisi (Zero-GC Update).
/// </summary>
public class DoorInteractionController : MonoBehaviour
{
    private const float MaxInteractDist = 2.9f;

    [Header("Bog'lanishlar")]
    public Camera playerCamera;
    public FpsWeaponController fpsWeapon;
    public StealthTakedownController stealthTakedown;

    public TacticalDoor FocusedDoor { get; private set; }

    void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (stealthTakedown == null) stealthTakedown = GetComponent<StealthTakedownController>();
    }

    void Update()
    {
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        bool inVehicle = mgr != null &&
                         ((mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle) ||
                          (mgr.missionController != null && mgr.missionController.IsPlayerDrivingEscapeCar));
        if ((mgr != null && mgr.IsOverlayOpen) ||
            inVehicle ||
            (stealthTakedown != null && stealthTakedown.IsPerformingTakedown) ||
            (fpsWeapon != null && (!fpsWeapon.InputEnabled || fpsWeapon.FocusedPickup != null)))
        {
            FocusedDoor = null;
            return;
        }

        FindBestDoor();

        Keyboard kb = Keyboard.current;
        if (FocusedDoor != null && ((kb != null && kb.eKey.wasPressedThisFrame) || GamepadInput.InteractPressed))
        {
            FocusedDoor.Toggle(transform.position);
            if (fpsWeapon != null)
            {
                fpsWeapon.PlayDoorOpenReach();
            }
        }
    }

    private void FindBestDoor()
    {
        FocusedDoor = null;
        if (playerCamera == null || TacticalDoor.AllDoors.Count == 0) return;

        Vector3 camPos = playerCamera.transform.position;
        Vector3 camFwd = playerCamera.transform.forward;
        float bestDistSq = MaxInteractDist * MaxInteractDist;

        for (int i = 0; i < TacticalDoor.AllDoors.Count; i++)
        {
            TacticalDoor door = TacticalDoor.AllDoors[i];
            if (door == null || !door.isActiveAndEnabled) continue;

            Vector3 toDoor = door.InteractionPoint - camPos;
            float distSq = toDoor.sqrMagnitude;
            if (distSq > bestDistSq || distSq < 0.01f) continue;

            float dot = Vector3.Dot(camFwd, toDoor / Mathf.Sqrt(distSq));
            if (dot < 0.42f) continue;

            bestDistSq = distSq;
            FocusedDoor = door;
        }
    }
}
