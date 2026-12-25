using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Global [F] taktik qurol fonari: askarning orqasidan emas, qurol/bosh oldidan
/// to'g'ridan-to'g'ri nishon olingan nuqtani kuchli yoritadi (FPS va TPS da ham).
/// </summary>
public class PlayerFlashlightController : MonoBehaviour
{
    public static PlayerFlashlightController Instance { get; private set; }

    public Camera playerCamera;
    public StealthTakedownController stealthController;

    public bool IsFlashlightOn { get; private set; }

    private Light spotLight;
    private Light bounceLight;
    private PlayerCameraRig camRig;
    private AudioSource clickAudio;
    private readonly RaycastHit[] aimHitBuf = new RaycastHit[16];
    private float nextAimProbeTime;
    private bool cachedHasHit;
    private float cachedBestHitDist = 42f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (stealthController == null) stealthController = GetComponent<StealthTakedownController>();
        camRig = GetComponent<PlayerCameraRig>();

        clickAudio = gameObject.AddComponent<AudioSource>();
        clickAudio.playOnAwake = false;
        clickAudio.spatialBlend = 0f;
        clickAudio.volume = 0.80f;

        AttachLight();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (spotLight != null) Destroy(spotLight.gameObject);
        if (bounceLight != null) Destroy(bounceLight.gameObject);
    }

    private void AttachLight()
    {
        if (spotLight == null)
        {
            GameObject flObj = new GameObject("TacticalWeaponFlashlight");
            flObj.transform.SetParent(transform, true);

            spotLight = flObj.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.renderMode = LightRenderMode.Auto;
            spotLight.color = new Color(1.0f, 0.96f, 0.88f);
            spotLight.range = 56f;
            spotLight.spotAngle = 48f;
            spotLight.innerSpotAngle = 22f;
            spotLight.intensity = 46f;
            spotLight.shadows = LightShadows.None;
            spotLight.enabled = false;
        }

        if (bounceLight == null)
        {
            GameObject bounceObj = new GameObject("TacticalFlashlightBounce");
            bounceObj.transform.SetParent(transform, true);

            bounceLight = bounceObj.AddComponent<Light>();
            bounceLight.type = LightType.Point;
            bounceLight.renderMode = LightRenderMode.Auto;
            bounceLight.color = new Color(1.0f, 0.96f, 0.88f);
            bounceLight.range = 12f;
            bounceLight.intensity = 0f;
            bounceLight.shadows = LightShadows.None;
            bounceLight.enabled = false;
        }
    }

    public void SetFlashlight(bool on, bool playSound = false)
    {
        IsFlashlightOn = on;
        if (!on)
        {
            if (spotLight != null) spotLight.enabled = false;
            if (bounceLight != null) bounceLight.enabled = false;
        }
        if (playSound && clickAudio != null)
        {
            clickAudio.pitch = Random.Range(0.96f, 1.05f);
            clickAudio.PlayOneShot(TacticalAudioBank.GetFlashlightClickClip(), 0.78f);
        }
    }

    void Update()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (camRig == null) camRig = GetComponent<PlayerCameraRig>();
        if (spotLight == null) AttachLight();

        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        if (mgr != null && (mgr.IsOverlayOpen || mgr.IsLocalDead)) return;

        if (stealthController != null && (stealthController.CurrentTarget != null || stealthController.IsPerformingTakedown))
        {
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.fKey.wasPressedThisFrame || kb.tKey.wasPressedThisFrame)
        {
            SetFlashlight(!IsFlashlightOn, true);
        }
    }

    void LateUpdate()
    {
        if (spotLight == null) AttachLight();
        if (spotLight == null) return;

        if (playerCamera == null) playerCamera = Camera.main;
        bool inHelicopter = FlyableHelicopterController.ActiveFlyingInstance != null &&
                            FlyableHelicopterController.ActiveFlyingInstance.IsFlying;
        ArenaMatchManager mgr = ArenaMatchManager.Instance;
        bool dead = mgr != null && mgr.IsLocalDead;

        if (!IsFlashlightOn || playerCamera == null || inHelicopter || dead)
        {
            spotLight.enabled = false;
            if (bounceLight != null) bounceLight.enabled = false;
            return;
        }

        Transform camT = playerCamera.transform;
        Ray aimRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (Time.time >= nextAimProbeTime)
        {
            nextAimProbeTime = Time.time + 0.05f;
            bool probeHit = false;
            float probeDist = 65f;
            int hitCount = Physics.RaycastNonAlloc(aimRay, aimHitBuf, 65f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = aimHitBuf[i].collider;
                if (col == null) continue;
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (aimHitBuf[i].distance < 0.25f) continue;

                if (aimHitBuf[i].distance < probeDist)
                {
                    probeDist = aimHitBuf[i].distance;
                    probeHit = true;
                }
            }
            cachedHasHit = probeHit;
            cachedBestHitDist = probeHit ? probeDist : 42f;
        }

        bool hasHit = cachedHasHit;
        float bestHitDist = cachedBestHitDist;
        Vector3 aimTarget = aimRay.GetPoint(bestHitDist);

        bool isFirstPerson = camRig == null || camRig.IsFirstPerson;
        Vector3 emitterPos;
        if (isFirstPerson)
        {
            // Birinchi shaxsda: qo'l va qurol stvolidan oldinda (o'z soya va qurol qoplamasi tushmaydi):
            float fwdOffset = hasHit ? Mathf.Clamp(bestHitDist - 0.22f, 0.18f, 0.90f) : 0.90f;
            emitterPos = camT.position + camT.forward * fwdOffset + camT.right * 0.14f - camT.up * 0.08f;
        }
        else
        {
            // Uchinchi shaxsda: askar orqasidan emas, ko'krak/qurol oldidan oldinga nur taratadi:
            Vector3 chestBase = transform.position + Vector3.up * 1.44f;
            Vector3 flatFwd = new Vector3(camT.forward.x, 0f, camT.forward.z);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = transform.forward;
            else flatFwd.Normalize();

            float fwdChest = hasHit ? Mathf.Clamp(Vector3.Distance(chestBase, aimTarget) - 0.25f, 0.35f, 0.78f) : 0.78f;
            emitterPos = chestBase + flatFwd * fwdChest + camT.right * 0.22f;
        }

        Vector3 beamDir = (aimTarget - emitterPos);
        if (beamDir.sqrMagnitude < 0.0004f) beamDir = camT.forward;

        if (!spotLight.gameObject.activeSelf) spotLight.gameObject.SetActive(true);
        spotLight.transform.position = emitterPos;
        spotLight.transform.rotation = Quaternion.LookRotation(beamDir.normalized);
        spotLight.enabled = true;

        if (bounceLight != null)
        {
            bool allowBounce = mgr != null && mgr.Mode == MatchMode.Campaign;
            if (allowBounce && hasHit && bestHitDist < 42f)
            {
                if (!bounceLight.gameObject.activeSelf) bounceLight.gameObject.SetActive(true);
                bounceLight.transform.position = aimTarget - aimRay.direction * 0.45f;
                bounceLight.intensity = Mathf.Lerp(6.2f, 1.8f, bestHitDist / 42f);
                bounceLight.enabled = true;
            }
            else
            {
                bounceLight.enabled = false;
            }
        }
    }
}
