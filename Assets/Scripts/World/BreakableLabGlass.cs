using System;
using UnityEngine;

/// <summary>
/// Bio-laboratoriya kapsulasining sindiriladigan himoya oynasi:
/// - 1-zarbada o'rgimchak to'ri kabi yoriladi (darz ketish ovozi + tekstura)
/// - 2-zarbada (yoki yaqin pichoq/shotgun zarbasida) sinib parchalanadi va ichidagi maxluqni uyg'otadi
/// </summary>
public class BreakableLabGlass : MonoBehaviour, IDamageable
{
    private struct ShardSlot
    {
        public GameObject Obj;
        public Transform Tr;
        public Vector3 Vel;
        public Vector3 AngVel;
    }

    private const int ShardCount = 18;

    private LabMonsterAgent occupant;
    private Light chamberLight;
    private Renderer monitorRenderer;
    private GameObject wiresRoot;
    private Material intactMat;
    private Material crackedMat;
    private Material alarmMonitorMat;
    private Action<string> onBreach;
    private string occupantLabel;

    private Renderer glassRenderer;
    private Collider glassCollider;
    private AudioSource spatialAudio;

    private float health = 24f;
    private bool isCracked;
    private bool isShattered;
    private bool shardsActive;
    private float shardsElapsed;
    private float alarmElapsed;
    private ShardSlot[] shards;
    private Vector3 boxBoundsSize = new Vector3(3.6f, 2.7f, 0.08f);

    public void Initialize(
        LabMonsterAgent creature,
        Light lightRef,
        Renderer monitorRef,
        Material intactGlassMat,
        Material crackedGlassMat,
        Material alarmScreenMat,
        Action<string> breachCallback,
        string label,
        GameObject wiresObj = null)
    {
        occupant = creature;
        chamberLight = lightRef;
        monitorRenderer = monitorRef;
        wiresRoot = wiresObj;
        intactMat = intactGlassMat;
        crackedMat = crackedGlassMat;
        alarmMonitorMat = alarmScreenMat;
        onBreach = breachCallback;
        occupantLabel = label;

        glassRenderer = GetComponent<Renderer>();
        glassCollider = GetComponent<Collider>();
        if (glassCollider is BoxCollider bc)
        {
            boxBoundsSize = new Vector3(
                bc.size.x * transform.lossyScale.x,
                bc.size.y * transform.lossyScale.y,
                bc.size.z * transform.lossyScale.z);
        }
        else
        {
            boxBoundsSize = transform.lossyScale;
        }

        if (glassRenderer != null && intactMat != null)
        {
            glassRenderer.sharedMaterial = intactMat;
        }

        spatialAudio = gameObject.AddComponent<AudioSource>();
        spatialAudio.playOnAwake = false;
        spatialAudio.spatialBlend = 1.0f;
        spatialAudio.minDistance = 1.6f;
        spatialAudio.maxDistance = 28f;
        spatialAudio.rolloffMode = AudioRolloffMode.Logarithmic;
        spatialAudio.dopplerLevel = 0f;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (isShattered || amount <= 0f) return;

        health -= amount;
        if (health > 0f)
        {
            if (!isCracked)
            {
                isCracked = true;
                if (glassRenderer != null && crackedMat != null)
                {
                    glassRenderer.sharedMaterial = crackedMat;
                }
                if (spatialAudio != null)
                {
                    spatialAudio.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
                    spatialAudio.PlayOneShot(TacticalAudioBank.GetGlassCrackClip(), 0.90f);
                }
                if (occupant != null)
                {
                    occupant.NotifyGlassCracked();
                }
            }
            return;
        }

        ShatterGlass(hitPoint, hitNormal);
    }

    private void ShatterGlass(Vector3 hitPoint, Vector3 hitNormal)
    {
        isShattered = true;

        if (glassCollider != null) glassCollider.enabled = false;
        if (glassRenderer != null) glassRenderer.enabled = false;

        if (spatialAudio != null)
        {
            spatialAudio.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            spatialAudio.PlayOneShot(TacticalAudioBank.GetGlassShatterClip(), 1.0f);
        }

        SpawnGlassShards(hitPoint, hitNormal);

        if (chamberLight != null)
        {
            chamberLight.color = new Color(1.0f, 0.18f, 0.14f);
            chamberLight.intensity = 24f;
        }

        if (monitorRenderer != null && alarmMonitorMat != null)
        {
            monitorRenderer.sharedMaterial = alarmMonitorMat;
        }

        if (wiresRoot != null)
        {
            wiresRoot.SetActive(false);
        }

        if (occupant != null)
        {
            occupant.AwakenFromChamber();
        }

        onBreach?.Invoke(occupantLabel);
    }

    private void SpawnGlassShards(Vector3 hitPoint, Vector3 hitNormal)
    {
        shards = new ShardSlot[ShardCount];
        shardsActive = true;
        shardsElapsed = 0f;

        Vector3 pushDir = hitNormal.sqrMagnitude > 0.001f ? -hitNormal.normalized : transform.forward;
        float halfW = Mathf.Max(0.8f, boxBoundsSize.x * 0.42f);
        float halfH = Mathf.Max(0.6f, boxBoundsSize.y * 0.42f);

        for (int i = 0; i < ShardCount; i++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "GlassShard";
            Collider col = shard.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = shard.GetComponent<Renderer>();
            if (r != null)
            {
                if (intactMat != null) r.sharedMaterial = intactMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Vector3 localJitter = new Vector3(
                UnityEngine.Random.Range(-halfW, halfW),
                UnityEngine.Random.Range(-halfH, halfH),
                0f);
            Vector3 worldSpawn = Vector3.Lerp(
                transform.position + transform.rotation * localJitter,
                hitPoint,
                0.28f);

            shard.transform.position = worldSpawn;
            shard.transform.rotation = UnityEngine.Random.rotation;
            shard.transform.localScale = new Vector3(
                UnityEngine.Random.Range(0.08f, 0.22f),
                UnityEngine.Random.Range(0.08f, 0.24f),
                0.025f);

            Vector3 burstVel = pushDir * UnityEngine.Random.Range(2.2f, 5.2f) +
                transform.right * UnityEngine.Random.Range(-2.2f, 2.2f) +
                Vector3.up * UnityEngine.Random.Range(-0.5f, 2.6f);

            shards[i] = new ShardSlot
            {
                Obj = shard,
                Tr = shard.transform,
                Vel = burstVel,
                AngVel = new Vector3(
                    UnityEngine.Random.Range(-420f, 420f),
                    UnityEngine.Random.Range(-420f, 420f),
                    UnityEngine.Random.Range(-420f, 420f))
            };
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (isShattered && chamberLight != null)
        {
            alarmElapsed += dt;
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(alarmElapsed * 5.5f));
            chamberLight.intensity = 10f + 16f * pulse;
        }

        if (!shardsActive || shards == null) return;

        shardsElapsed += dt;
        for (int i = 0; i < shards.Length; i++)
        {
            ref ShardSlot s = ref shards[i];
            if (s.Obj == null) continue;

            s.Vel.y -= 16f * dt;
            Vector3 pos = s.Tr.position + s.Vel * dt;
            if (pos.y <= 0.03f)
            {
                pos.y = 0.03f;
                s.Vel.y = Mathf.Abs(s.Vel.y) * 0.25f;
                s.Vel.x *= 0.65f;
                s.Vel.z *= 0.65f;
                s.AngVel *= 0.5f;
            }
            s.Tr.position = pos;
            s.Tr.Rotate(s.AngVel * dt, Space.Self);
        }

        if (shardsElapsed >= 2.2f)
        {
            shardsActive = false;
            CleanupShards();
        }
    }

    void OnDestroy()
    {
        CleanupShards();
    }

    private void CleanupShards()
    {
        if (shards == null) return;
        for (int i = 0; i < shards.Length; i++)
        {
            if (shards[i].Obj != null)
            {
                Destroy(shards[i].Obj);
                shards[i].Obj = null;
            }
        }
        shards = null;
    }
}
