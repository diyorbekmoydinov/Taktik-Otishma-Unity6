using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Call of Duty uslubidagi [F] Yashirin Pichoq O'ldirish (Stealth Takedown) boshqaruvchisi (Zero-GC Update).
/// Gaplashib turgan yoki orqasi o'girilgan botga yaqinlashganda [F] bosilsa, pichoq zarbasi animatsiyasini ijro etadi.
/// </summary>
public class StealthTakedownController : MonoBehaviour
{
    private const float TakedownDuration = 0.85f;
    private const float StabImpactTime = 0.24f;

    [Header("Bog'lanishlar")]
    public PlayerMovement playerMovement;
    public FpsWeaponController fpsWeapon;
    public Camera playerCamera;
    public GameObject fpsHandsRoot;
    public GameObject rifleVisualRoot;
    public GameObject sharedKnifeRoot;
    public Animator sharedKnifeAnimator;

    public ArenaBotAgent CurrentTarget { get; private set; }
    public bool IsPerformingTakedown { get; private set; }

    private static readonly int StabHash = Animator.StringToHash("Stab");

    private AudioSource knifeAudio;
    private GameObject knifeRoot;
    private Animator knifeAnimator;
    private Vector3 knifeDefaultLocalPos;
    private Quaternion knifeDefaultLocalRot;

    private ArenaBotAgent activeTarget;
    private Vector3 targetBehindSpot;
    private Vector3 startPlayerPos;
    private float targetLookYaw;
    private float targetLookPitch;
    private float takedownTimer;
    private bool impactTriggered;
    private bool wasKnifeSlot;
    private bool usingUnifiedTakedown;

    void Start()
    {
        if (playerMovement == null) playerMovement = GetComponent<PlayerMovement>();
        if (playerCamera == null) playerCamera = Camera.main;

        knifeAudio = gameObject.AddComponent<AudioSource>();
        knifeAudio.playOnAwake = false;
        knifeAudio.spatialBlend = 0f;
        knifeAudio.volume = 1.0f;

        if (sharedKnifeRoot != null)
        {
            knifeRoot = sharedKnifeRoot;
            knifeAnimator = sharedKnifeAnimator != null ? sharedKnifeAnimator : knifeRoot.GetComponentInChildren<Animator>();
            knifeDefaultLocalPos = knifeRoot.transform.localPosition;
            knifeDefaultLocalRot = knifeRoot.transform.localRotation;
        }
        else
        {
            SpawnKnifeRig();
        }
    }

    private void SpawnKnifeRig()
    {
        GameObject knifePrefab = Resources.Load<GameObject>("Weapons/Knife_FPS_Hands");
        if (knifePrefab == null || playerCamera == null) return;

        knifeRoot = Instantiate(knifePrefab, playerCamera.transform);
        knifeRoot.name = "Knife_FPS_Hands";
        knifeRoot.transform.localPosition = Vector3.zero;
        knifeRoot.transform.localRotation = Quaternion.identity;
        knifeDefaultLocalPos = knifeRoot.transform.localPosition;
        knifeDefaultLocalRot = knifeRoot.transform.localRotation;
        knifeAnimator = knifeRoot.GetComponentInChildren<Animator>();
        knifeRoot.SetActive(false);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (IsPerformingTakedown)
        {
            UpdateTakedownSequence(dt);
            return;
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && mgr.IsOverlayOpen)
        {
            CurrentTarget = null;
            return;
        }

        FindBestTarget();

        Keyboard kb = Keyboard.current;
        if (CurrentTarget != null && kb != null && kb.fKey.wasPressedThisFrame)
        {
            if (CurrentTarget.CanBeStealthKilledFrom(transform.position, out Vector3 behindSpot))
            {
                BeginTakedown(CurrentTarget, behindSpot);
            }
        }
    }

    private void FindBestTarget()
    {
        CurrentTarget = null;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr == null || mgr.Bots.Count == 0 || playerCamera == null) return;

        Vector3 camPos = playerCamera.transform.position;
        Vector3 camFwd = playerCamera.transform.forward;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < mgr.Bots.Count; i++)
        {
            ArenaBotAgent bot = mgr.Bots[i];
            if (bot == null || bot.IsDead) continue;
            if (!bot.CanBeStealthKilledFrom(transform.position, out _)) continue;

            Vector3 toBot = (bot.transform.position + Vector3.up * 1.25f) - camPos;
            float distSq = toBot.sqrMagnitude;
            if (distSq < 0.01f) continue;

            float dot = Vector3.Dot(camFwd, toBot / Mathf.Sqrt(distSq));
            if (dot < 0.40f) continue;

            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                CurrentTarget = bot;
            }
        }
    }

    private void BeginTakedown(ArenaBotAgent target, Vector3 behindSpot)
    {
        activeTarget = target;
        CurrentTarget = null;
        IsPerformingTakedown = true;
        takedownTimer = 0f;
        impactTriggered = false;

        startPlayerPos = transform.position;
        targetBehindSpot = new Vector3(behindSpot.x, transform.position.y, behindSpot.z);

        Vector3 lookVec = (target.transform.position + Vector3.up * 1.38f) - (targetBehindSpot + Vector3.up * 1.60f);
        if (lookVec.sqrMagnitude < 0.01f) lookVec = target.transform.forward;
        Vector3 flatLook = new Vector3(lookVec.x, 0f, lookVec.z);
        targetLookYaw = flatLook.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(flatLook.normalized).eulerAngles.y
            : transform.eulerAngles.y;
        targetLookPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(lookVec.normalized.y, -0.9f, 0.9f)) * Mathf.Rad2Deg + 6f, -35f, 45f);

        wasKnifeSlot = fpsWeapon != null && fpsWeapon.IsKnifeEquipped;
        usingUnifiedTakedown = fpsWeapon != null && fpsWeapon.UsesUnifiedRig;

        if (playerMovement != null) playerMovement.InputEnabled = false;
        if (fpsWeapon != null) fpsWeapon.InputEnabled = false;

        if (usingUnifiedTakedown)
        {
            fpsWeapon.BeginForcedKnifeTakedown();
        }
        else
        {
            fpsWeapon?.SetActiveViewmodelVisible(false);
            if (rifleVisualRoot != null) rifleVisualRoot.SetActive(false);
            else if (fpsHandsRoot != null && !wasKnifeSlot && (fpsWeapon == null || !fpsWeapon.UsesMultiViewmodelMode)) fpsHandsRoot.SetActive(false);

            if (knifeRoot != null)
            {
                knifeRoot.transform.localPosition = knifeDefaultLocalPos;
                knifeRoot.transform.localRotation = knifeDefaultLocalRot;
                knifeRoot.SetActive(true);
                if (knifeAnimator == null) knifeAnimator = knifeRoot.GetComponentInChildren<Animator>();
                if (knifeAnimator != null)
                {
                    knifeAnimator.ResetTrigger(StabHash);
                    knifeAnimator.SetTrigger(StabHash);
                }
            }
        }
    }

    private void UpdateTakedownSequence(float dt)
    {
        takedownTimer += dt;

        if (takedownTimer <= StabImpactTime && playerMovement != null)
        {
            float moveT = Mathf.Clamp01(takedownTimer / StabImpactTime);
            float smoothT = Mathf.SmoothStep(0f, 1f, moveT);
            Vector3 desiredPos = Vector3.Lerp(startPlayerPos, targetBehindSpot, smoothT);
            playerMovement.MoveStepDuringCutscene(desiredPos - transform.position);

            float nextYaw = Mathf.LerpAngle(playerMovement.CameraYaw, targetLookYaw, dt * 16f);
            float nextPitch = Mathf.Lerp(playerMovement.CameraPitch, targetLookPitch, dt * 16f);
            playerMovement.SetLookAngles(nextYaw, nextPitch);
        }

        if (!usingUnifiedTakedown && knifeRoot != null)
        {
            float u = Mathf.Clamp01(takedownTimer / StabImpactTime);
            float lunge = takedownTimer <= StabImpactTime
                ? Mathf.Sin(u * Mathf.PI * 0.5f)
                : Mathf.Max(0f, 1f - (takedownTimer - StabImpactTime) / 0.35f);
            knifeRoot.transform.localPosition = knifeDefaultLocalPos + new Vector3(-0.02f * lunge, 0.02f * lunge, 0.14f * lunge);
            knifeRoot.transform.localRotation = knifeDefaultLocalRot * Quaternion.Euler(10f * lunge, -8f * lunge, 0f);
        }

        if (!impactTriggered && takedownTimer >= StabImpactTime)
        {
            impactTriggered = true;

            if (knifeAudio != null)
            {
                knifeAudio.pitch = Random.Range(0.95f, 1.05f);
                knifeAudio.PlayOneShot(TacticalAudioBank.GetKnifeStabClip(), 0.95f);
            }

            if (playerMovement != null)
            {
                playerMovement.SetLookAngles(targetLookYaw, Mathf.Clamp(targetLookPitch + 5f, -45f, 60f));
            }

            if (activeTarget != null && !activeTarget.IsDead)
            {
                Vector3 bloodOrigin = activeTarget.transform.position + Vector3.up * 1.38f - activeTarget.transform.forward * 0.12f;
                activeTarget.ExecuteStealthBackKill(bloodOrigin);
                ArenaMatchManager.Instance?.TriggerLocalHitFeedback(true, true);
            }
        }

        if (takedownTimer >= TakedownDuration)
        {
            EndTakedown();
        }
    }

    private void EndTakedown()
    {
        IsPerformingTakedown = false;
        activeTarget = null;

        if (usingUnifiedTakedown)
        {
            usingUnifiedTakedown = false;
            fpsWeapon?.EndForcedKnifeTakedown();
        }
        else
        {
            bool stayKnife = (fpsWeapon != null && fpsWeapon.IsKnifeEquipped) || wasKnifeSlot;
            if (knifeRoot != null)
            {
                knifeRoot.transform.localPosition = knifeDefaultLocalPos;
                knifeRoot.transform.localRotation = knifeDefaultLocalRot;
                knifeRoot.SetActive(stayKnife);
            }

            fpsWeapon?.SetActiveViewmodelVisible(!stayKnife);
            if (rifleVisualRoot != null)
            {
                rifleVisualRoot.SetActive(!stayKnife);
            }
            else if (fpsHandsRoot != null)
            {
                fpsHandsRoot.SetActive(true);
            }
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        bool canPlay = mgr == null || !mgr.IsOverlayOpen;
        if (playerMovement != null) playerMovement.InputEnabled = canPlay;
        if (fpsWeapon != null) fpsWeapon.InputEnabled = canPlay;
    }
}
