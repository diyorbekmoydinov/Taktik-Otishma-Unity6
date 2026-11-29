using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// [V] tugmasi bilan 1-shaxs (FPS) va 3-shaxs (TPS) kameralari orasida silliq almashish (PUBG uslubi).
/// Devor yaqinida kamera devor ichiga kirib ketmaydi va 1-shaxsda o'z tanamiz soyasi saqlanadi.
/// </summary>
public class PlayerCameraRig : MonoBehaviour
{
    [Header("Bog'lanishlar")]
    public PlayerMovement movement;
    public Transform cameraTransform;

    [Header("3-shaxs (TPS) sozlamalari")]
    public bool startInThirdPerson = true;
    public float thirdPersonDistance = 3.4f;
    public float shoulderOffsetX = 0.52f;
    public float shoulderOffsetY = 0.22f;
    public float collisionRadius = 0.22f;
    public float switchSpeed = 10f;

    public bool IsThirdPerson { get; private set; }

    private Renderer[] bodyRenderers;
    private bool bodyVisibleInCamera = true;
    private float tpsBlend;

    public void SetBodyRenderers(Renderer[] renderers)
    {
        bodyRenderers = renderers;
        ApplyBodyVisibility(tpsBlend >= 0.22f || IsThirdPerson);
    }

    void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        IsThirdPerson = startInThirdPerson;
        tpsBlend = IsThirdPerson ? 1f : 0f;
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

        IsThirdPerson = startInThirdPerson;
        tpsBlend = IsThirdPerson ? 1f : 0f;
        ApplyBodyVisibility(IsThirdPerson);
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.vKey.wasPressedThisFrame)
        {
            IsThirdPerson = !IsThirdPerson;
        }
    }

    void LateUpdate()
    {
        if (movement == null || cameraTransform == null) return;

        tpsBlend = Mathf.MoveTowards(tpsBlend, IsThirdPerson ? 1f : 0f, Time.deltaTime * switchSpeed);

        bool wantVisible = tpsBlend >= 0.22f;
        if (wantVisible != bodyVisibleInCamera)
        {
            ApplyBodyVisibility(wantVisible);
        }

        Quaternion pitchRot = Quaternion.Euler(movement.LookPitch, 0f, 0f);
        Vector3 fpsLocal = new Vector3(movement.BobOffset.x, movement.CurrentCamY + movement.BobOffset.y, 0f);
        Vector3 tpsLocal = fpsLocal;

        if (tpsBlend > 0.01f)
        {
            tpsLocal = ComputeThirdPersonLocalPos(pitchRot);
        }

        cameraTransform.localPosition = Vector3.Lerp(fpsLocal, tpsLocal, tpsBlend);
        cameraTransform.localRotation = pitchRot;
    }

    private Vector3 ComputeThirdPersonLocalPos(Quaternion pitchRot)
    {
        Vector3 localPivot = new Vector3(0f, movement.CurrentCamY, 0f);
        Vector3 desiredLocalOffset = pitchRot * new Vector3(shoulderOffsetX, shoulderOffsetY, -thirdPersonDistance);
        Vector3 worldPivot = transform.TransformPoint(localPivot);
        Vector3 worldDesired = transform.TransformPoint(localPivot + desiredLocalOffset);

        Vector3 dirVec = worldDesired - worldPivot;
        float desiredDist = dirVec.magnitude;
        if (desiredDist <= 0.05f) return localPivot + desiredLocalOffset;

        Vector3 dirNorm = dirVec / desiredDist;
        if (Physics.SphereCast(worldPivot, collisionRadius, dirNorm, out RaycastHit hit, desiredDist, ~0, QueryTriggerInteraction.Ignore) &&
            !hit.transform.IsChildOf(transform))
        {
            float clampedDist = Mathf.Max(0.45f, hit.distance - 0.08f);
            return transform.InverseTransformPoint(worldPivot + dirNorm * clampedDist);
        }

        return localPivot + desiredLocalOffset;
    }

    private void ApplyBodyVisibility(bool visible)
    {
        bodyVisibleInCamera = visible;
        if (bodyRenderers == null) return;

        ShadowCastingMode mode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            Renderer r = bodyRenderers[i];
            if (r != null) r.shadowCastingMode = mode;
        }
    }
}
