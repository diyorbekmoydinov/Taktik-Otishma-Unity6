using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Jon (Health) va Energiya Qalqoni (Shield) tizimi.
/// Ham O'yinchi (Player), ham Dushman Robot / Nishon kubiklariga birdek qo'yiladi.
/// </summary>
public class HealthComponent : MonoBehaviour, IDamageable
{
    [Header("Jon va Qalqon")]
    public float maxHealth = 100f;
    public float maxShield = 50f;
    public float shieldRegenDelay = 4.0f;
    public float shieldRegenRate = 12.0f;

    [Header("O'lim va Effektlar")]
    public bool destroyOnDeath = true;
    public Color hitFlashColor = new Color(0.2f, 0.9f, 1.0f, 1f);

    [Header("Hodisalar (Events)")]
    public UnityEvent onDamaged;
    public UnityEvent onDied;

    public float CurrentHealth { get; private set; }
    public float CurrentShield { get; private set; }
    public bool IsDead { get; private set; }

    private float lastDamageTime = -99f;
    private Renderer[] renderers;
    private MaterialPropertyBlock propBlock;
    private Coroutine flashRoutine;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    void Awake()
    {
        CurrentHealth = maxHealth;
        CurrentShield = maxShield;
        renderers = GetComponentsInChildren<Renderer>();
        propBlock = new MaterialPropertyBlock();
    }

    void Update()
    {
        if (IsDead || maxShield <= 0f) return;

        // Oxirgi zarbadan keyin biroz vaqt o'tsa qalqon avtomatik tiklanadi:
        if (CurrentShield < maxShield && Time.time - lastDamageTime >= shieldRegenDelay)
        {
            CurrentShield = Mathf.Min(maxShield, CurrentShield + shieldRegenRate * Time.deltaTime);
        }
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (IsDead || amount <= 0f) return;

        lastDamageTime = Time.time;
        float remaining = amount;

        // Avval energiya qalqoni zarbani yutadi:
        if (CurrentShield > 0f)
        {
            float absorbed = Mathf.Min(CurrentShield, remaining);
            CurrentShield -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0f)
        {
            CurrentHealth = Mathf.Max(0f, CurrentHealth - remaining);
        }

        onDamaged?.Invoke();
        TriggerHitFlash();

        if (CurrentHealth <= 0f)
        {
            Die();
        }
    }

    private void TriggerHitFlash()
    {
        if (!gameObject.activeInHierarchy || renderers == null || renderers.Length == 0) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        SetFlashTint(true);
        yield return new WaitForSeconds(0.08f);
        SetFlashTint(false);
        flashRoutine = null;
    }

    private void SetFlashTint(bool active)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(propBlock);
            if (active)
            {
                propBlock.SetColor(BaseColorId, hitFlashColor);
                propBlock.SetColor(ColorId, hitFlashColor);
            }
            else
            {
                propBlock.Clear();
            }
            r.SetPropertyBlock(propBlock);
        }
    }

    public void ResetFull()
    {
        CurrentHealth = maxHealth;
        CurrentShield = maxShield;
        IsDead = false;
        lastDamageTime = -99f;
    }

    public void SetVitals(float health, float shield, bool dead)
    {
        CurrentHealth = Mathf.Clamp(health, 0f, maxHealth);
        CurrentShield = Mathf.Clamp(shield, 0f, maxShield);
        IsDead = dead;
    }

    private void Die()
    {
        if (IsDead) return;
        IsDead = true;
        onDied?.Invoke();

        if (destroyOnDeath)
        {
            Destroy(gameObject);
        }
    }
}
