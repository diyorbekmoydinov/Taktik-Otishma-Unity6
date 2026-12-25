using UnityEngine;

/// <summary>
/// Tarmoqdagi boshqa o'yinchining to'liq harbiy askar ko'rinishi (SoldierVisual + AK-74M + Hitbox + 3D ovoz).
/// Zero-GC Update interpolyatsiyasi bilan.
/// </summary>
public class RemoteSoldierAvatar : MonoBehaviour
{
    public int PlayerId { get; private set; }
    public string PlayerName { get; private set; }
    public bool IsDead { get; private set; }

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int VerticalVelHash = Animator.StringToHash("VerticalVel");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");

    private Animator animator;
    private Renderer[] renderers;
    private Collider[] hitboxes;
    private SphereCollider headCollider;
    private CapsuleCollider bodyCollider;
    private WeaponHandMount handMount;
    private AudioSource spatialAudio;
    private Light muzzleFlashLight;
    private GameObject teamMarkerObj;

    private Vector3 targetPos;
    private float targetYaw;
    private float targetMoveX;
    private float targetMoveZ;
    private float targetSpeed;
    private float targetVertVel;
    private bool targetGrounded = true;
    private bool targetCrouching;
    private bool targetAiming = true;
    private float muzzleLightTimer;

    public void Initialize(int playerId, string playerName, Vector3 spawnPos, float yaw)
    {
        PlayerId = playerId;
        PlayerName = string.IsNullOrWhiteSpace(playerName) ? ("Askar_" + playerId) : playerName;
        targetPos = spawnPos;
        targetYaw = yaw;

        transform.position = spawnPos;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        GameObject soldierPrefab = Resources.Load<GameObject>("Player/SoldierVisual");
        if (soldierPrefab != null)
        {
            GameObject visual = Instantiate(soldierPrefab, transform);
            visual.name = "RemoteSoldierVisual";
            visual.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            animator = visual.GetComponentInChildren<Animator>();
            handMount = visual.GetComponent<WeaponHandMount>();
            if (handMount != null)
            {
                handMount.enableToggleKey = false;
                handMount.startEquipped = true;

                GameObject akPrefab = Resources.Load<GameObject>("Weapons/AK74M_Weapon");
                if (akPrefab != null)
                {
                    GameObject akObj = Instantiate(akPrefab);
                    akObj.name = "Remote_AK74M";
                    SciFiWeapon sw = akObj.GetComponent<SciFiWeapon>();
                    if (sw != null) sw.enabled = false;
                    handMount.EquipWeapon(akObj.transform);

                    Transform muzzle = akObj.transform.Find("MuzzlePoint");
                    if (muzzle != null)
                    {
                        GameObject fl = new GameObject("RemoteMuzzleLight");
                        fl.transform.SetParent(muzzle, false);
                        muzzleFlashLight = fl.AddComponent<Light>();
                        muzzleFlashLight.type = LightType.Point;
                        muzzleFlashLight.color = new Color(1.0f, 0.72f, 0.28f, 1f);
                        muzzleFlashLight.range = 5.0f;
                        muzzleFlashLight.intensity = 4.0f;
                        muzzleFlashLight.enabled = false;
                    }
                }
            }
        }
        else
        {
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.transform.SetParent(transform, false);
            fallback.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Destroy(fallback.GetComponent<Collider>());
        }

        BuildHitboxes();

        renderers = GetComponentsInChildren<Renderer>(true);

        spatialAudio = gameObject.AddComponent<AudioSource>();
        spatialAudio.playOnAwake = false;
        spatialAudio.spatialBlend = 1.0f;
        spatialAudio.minDistance = 2.0f;
        spatialAudio.maxDistance = 45f;
        spatialAudio.rolloffMode = AudioRolloffMode.Linear;
    }

    public void ApplyTeamMarker(bool showTeamMarker, int teamId)
    {
        if (teamMarkerObj != null)
        {
            Destroy(teamMarkerObj);
            teamMarkerObj = null;
        }
        if (!showTeamMarker) return;

        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.name = teamId == 0 ? "TeamMarker_Blue" : "TeamMarker_Red";
        marker.transform.SetParent(transform, false);
        marker.transform.localPosition = new Vector3(0f, 2.08f, 0f);
        marker.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
        marker.transform.localScale = new Vector3(0.14f, 0.14f, 0.14f);
        Collider col = marker.GetComponent<Collider>();
        if (col != null) Destroy(col);
        Renderer r = marker.GetComponent<Renderer>();
        if (r != null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            Material m = new Material(sh);
            Color c = teamId == 0 ? new Color(0.18f, 0.72f, 1.0f, 1f) : new Color(1.0f, 0.24f, 0.20f, 1f);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        teamMarkerObj = marker;
    }

    private void BuildHitboxes()
    {
        GameObject bodyObj = new GameObject("BodyHitbox");
        bodyObj.transform.SetParent(transform, false);
        bodyCollider = bodyObj.AddComponent<CapsuleCollider>();
        bodyCollider.radius = 0.34f;
        bodyCollider.height = 1.42f;
        bodyCollider.center = new Vector3(0f, 0.71f, 0f);
        RemotePlayerHitbox bodyHit = bodyObj.AddComponent<RemotePlayerHitbox>();
        bodyHit.ownerPlayerId = PlayerId;
        bodyHit.isHead = false;
        bodyHit.avatar = this;

        GameObject headObj = new GameObject("HeadHitbox");
        headObj.transform.SetParent(transform, false);
        headCollider = headObj.AddComponent<SphereCollider>();
        headCollider.radius = 0.21f;
        headCollider.center = new Vector3(0f, 1.62f, 0f);
        RemotePlayerHitbox headHit = headObj.AddComponent<RemotePlayerHitbox>();
        headHit.ownerPlayerId = PlayerId;
        headHit.isHead = true;
        headHit.avatar = this;

        hitboxes = new Collider[] { bodyCollider, headCollider };
    }

    public void ApplyNetworkState(in PlayerNetState state)
    {
        targetPos = state.Position;
        targetYaw = state.Yaw;
        targetMoveX = state.MoveX;
        targetMoveZ = state.MoveZ;
        targetSpeed = state.Speed;
        targetVertVel = state.VerticalVel;
        targetGrounded = (state.Flags & 1) != 0;
        targetCrouching = (state.Flags & 2) != 0;
        targetAiming = (state.Flags & 4) != 0;

        bool weaponEquipped = (state.Flags & 8) != 0;
        if (handMount != null && handMount.IsWeaponEquipped != weaponEquipped)
        {
            handMount.SetWeaponEquipped(weaponEquipped);
        }

        if (headCollider != null)
        {
            headCollider.center = new Vector3(0f, targetCrouching ? 1.02f : 1.62f, 0f);
        }
        if (bodyCollider != null)
        {
            bodyCollider.height = targetCrouching ? 0.90f : 1.42f;
            bodyCollider.center = new Vector3(0f, targetCrouching ? 0.45f : 0.71f, 0f);
        }
    }

    public void PlayRemoteShot(Vector3 muzzlePos, Vector3 targetPoint, Vector3 hitNormal, bool hasHit)
    {
        if (IsDead) return;

        BallisticPool pool = BallisticPool.GetOrCreate();
        pool.SpawnBullet(muzzlePos, targetPoint, hitNormal, hasHit);
        pool.EjectCasing(muzzlePos - transform.forward * 0.25f, transform.rotation);

        if (muzzleFlashLight != null)
        {
            muzzleFlashLight.enabled = true;
            muzzleLightTimer = 0.045f;
        }

        if (spatialAudio != null)
        {
            spatialAudio.pitch = Random.Range(0.94f, 1.06f);
            spatialAudio.PlayOneShot(TacticalAudioBank.GetRifleShotClip(), 0.75f);
        }
    }

    public void SetDead(bool dead)
    {
        IsDead = dead;
        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = !dead;
            }
        }
        if (hitboxes != null)
        {
            for (int i = 0; i < hitboxes.Length; i++)
            {
                if (hitboxes[i] != null) hitboxes[i].enabled = !dead;
            }
        }
        if (teamMarkerObj != null)
        {
            teamMarkerObj.SetActive(!dead);
        }
    }

    public void Teleport(Vector3 pos, float yaw)
    {
        targetPos = pos;
        targetYaw = yaw;
        transform.position = pos;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (muzzleLightTimer > 0f)
        {
            muzzleLightTimer -= dt;
            if (muzzleLightTimer <= 0f && muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = false;
            }
        }

        if (IsDead) return;

        transform.position = Vector3.Lerp(transform.position, targetPos, dt * 16f);
        Quaternion rotTarget = Quaternion.Euler(0f, targetYaw, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotTarget, dt * 16f);

        if (animator != null)
        {
            animator.SetFloat(MoveXHash, targetMoveX, 0.08f, dt);
            animator.SetFloat(MoveZHash, targetMoveZ, 0.08f, dt);
            animator.SetFloat(SpeedHash, targetSpeed);
            animator.SetFloat(VerticalVelHash, targetVertVel);
            animator.SetBool(IsGroundedHash, targetGrounded);
            animator.SetBool(IsCrouchingHash, targetCrouching);
            animator.SetBool(IsAimingHash, targetAiming);
        }
    }
}
