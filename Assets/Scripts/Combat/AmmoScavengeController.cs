using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Harbiy o'q-dori qutisi (yashil po'lat sandiq) — [E] bilan o'yinchining barcha qurollariga patron qo'shadi.
/// </summary>
public class AmmoSupplyCrate : MonoBehaviour
{
    public static readonly List<AmmoSupplyCrate> AllCrates = new List<AmmoSupplyCrate>(12);

    public int rifleRounds = 60;
    public int shotgunShells = 14;
    public GameObject ammoVisualTop;

    public bool IsLooted { get; private set; }
    public Vector3 InteractionPoint => transform.position + Vector3.up * 0.42f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AllCrates.Clear();
    }

    void OnEnable()
    {
        if (!AllCrates.Contains(this))
        {
            AllCrates.Add(this);
        }
    }

    void OnDisable()
    {
        AllCrates.Remove(this);
    }

    public bool TryLoot(out int outRifle, out int outShotgun)
    {
        outRifle = 0;
        outShotgun = 0;
        if (IsLooted) return false;

        IsLooted = true;
        outRifle = rifleRounds;
        outShotgun = shotgunShells;
        if (ammoVisualTop != null) ammoVisualTop.SetActive(false);
        return true;
    }
}

/// <summary>
/// O'lgan askarlar yonidan hamda harbiy o'q-dori qutilaridan [E] tugmasi orqali real patron yig'ish tizimi (Zero-GC).
/// </summary>
public class AmmoScavengeController : MonoBehaviour
{
    public Camera playerCamera;
    public FpsWeaponController fpsWeapon;
    public DoorInteractionController doorInteraction;

    public string FocusedLootPrompt { get; private set; } = string.Empty;
    public string PickupToastText { get; private set; } = string.Empty;
    public float PickupToastTimer { get; private set; }

    private AmmoSupplyCrate focusedCrate;
    private ArenaBotAgent focusedBot;

    void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (fpsWeapon == null) fpsWeapon = GetComponentInChildren<FpsWeaponController>();
        if (doorInteraction == null) doorInteraction = GetComponent<DoorInteractionController>();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (PickupToastTimer > 0f)
        {
            PickupToastTimer = Mathf.Max(0f, PickupToastTimer - dt);
            if (PickupToastTimer <= 0f) PickupToastText = string.Empty;
        }

        FocusedLootPrompt = string.Empty;
        focusedCrate = null;
        focusedBot = null;

        if (playerCamera == null || fpsWeapon == null) return;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        bool inVehicle = mgr != null &&
                         ((mgr.openCityController != null && mgr.openCityController.IsPlayerOperatingVehicle) ||
                          (mgr.missionController != null && mgr.missionController.IsPlayerDrivingEscapeCar));
        if ((mgr != null && (mgr.IsOverlayOpen || mgr.IsLocalDead)) || inVehicle || !fpsWeapon.InputEnabled) return;

        // Agar eshik yoki qurol ko'tarish aktiv bo'lsa, o'sha bilan to'qnashmaslik uchun navbatni tekshiramiz:
        if (fpsWeapon.FocusedPickup != null) return;
        if (doorInteraction != null && doorInteraction.FocusedDoor != null) return;

        FindBestLootTarget();

        if (focusedCrate == null && focusedBot == null) return;

        Keyboard kb = Keyboard.current;
        if ((kb != null && kb.eKey.wasPressedThisFrame) || GamepadInput.InteractPressed)
        {
            PerformLoot();
        }
    }

    private void FindBestLootTarget()
    {
        Vector3 camPos = playerCamera.transform.position;
        Vector3 camFwd = playerCamera.transform.forward;
        float bestDistSq = 2.75f * 2.75f;

        for (int i = 0; i < AmmoSupplyCrate.AllCrates.Count; i++)
        {
            AmmoSupplyCrate crate = AmmoSupplyCrate.AllCrates[i];
            if (crate == null || !crate.isActiveAndEnabled || crate.IsLooted) continue;

            Vector3 toCrate = crate.InteractionPoint - camPos;
            float dSq = toCrate.sqrMagnitude;
            if (dSq > bestDistSq || dSq < 0.01f) continue;

            float dot = Vector3.Dot(camFwd, toCrate / Mathf.Sqrt(dSq));
            if (dot < 0.32f) continue;

            bestDistSq = dSq;
            focusedCrate = crate;
            focusedBot = null;
        }

        if (focusedCrate != null)
        {
            FocusedLootPrompt = $"[E]  O'Q-DORI QUTISI (+{focusedCrate.rifleRounds} / +{focusedCrate.shotgunShells})";
            return;
        }

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr == null) return;

        Vector3 playerPos = transform.position;
        float bestBotDistSq = 2.75f * 2.75f;
        for (int i = 0; i < mgr.Bots.Count; i++)
        {
            ArenaBotAgent bot = mgr.Bots[i];
            if (bot == null || !bot.IsDead || !bot.HasAmmoLoot) continue;

            Vector3 delta = bot.transform.position - playerPos;
            delta.y *= 0.5f;
            float dSq = delta.sqrMagnitude;
            if (dSq > bestBotDistSq) continue;

            bestBotDistSq = dSq;
            focusedBot = bot;
        }

        if (focusedBot != null)
        {
            FocusedLootPrompt = "[E]  O'LGAN ASKARDAN O'Q OLISH";
        }
    }

    private void PerformLoot()
    {
        if (focusedCrate != null)
        {
            int added = fpsWeapon.AddAmmoForAllFirearms(focusedCrate.rifleRounds, focusedCrate.shotgunShells);
            int addedNades = TacticalGrenadeSystem.AddGrenades(2);
            if (added <= 0 && addedNades <= 0)
            {
                ShowToast("O'Q VA GRANATA ZAXIRASI TO'LA");
                return;
            }
            focusedCrate.TryLoot(out _, out _);
            ArenaMatchManager.Instance?.AddStimpack(1);
            PlayLootSound();
            string msg = addedNades > 0 ? $"+{added} PATRON  |  +{addedNades} GRANATA  |  +1 DORI" : $"+{added} PATRON  |  +1 DORI";
            ShowToast(msg);
            return;
        }

        if (focusedBot != null)
        {
            if (!focusedBot.CanPreviewLoot(out int rifleHint, out int shotgunHint)) return;
            int added = fpsWeapon.AddAmmoForAllFirearms(rifleHint, shotgunHint);
            int addedNades = TacticalGrenadeSystem.AddGrenades(1);
            if (added <= 0 && addedNades <= 0)
            {
                ShowToast("O'Q ZAXIRASI TO'LA");
                return;
            }
            focusedBot.TryLootAmmo(out _, out _);
            PlayLootSound();
            string msg = addedNades > 0 ? $"+{added} PATRON  |  +{addedNades} GRANATA" : $"+{added} PATRON OLINDI";
            ShowToast(msg);
        }
    }

    private void PlayLootSound()
    {
        AudioClip clip = TacticalAudioBank.GetReloadMagInClip(fpsWeapon.ActiveWeaponId);
        if (clip != null)
        {
            AudioSource.PlayClipAtPoint(clip, transform.position, 0.85f);
        }
    }

    private void ShowToast(string text)
    {
        PickupToastText = text;
        PickupToastTimer = 2.2f;
    }
}
