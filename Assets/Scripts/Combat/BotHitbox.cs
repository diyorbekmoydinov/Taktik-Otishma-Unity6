using UnityEngine;

/// <summary>
/// AI Botning tana yoki bosh Hitbox qismi (Headshot uchun 2x zarar).
/// </summary>
public class BotHitbox : MonoBehaviour, IDamageable
{
    public ArenaBotAgent bot;
    public bool isHead;

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        TakeBallisticHit(amount, hitPoint, hitNormal, Vector3.zero, 0f);
    }

    public void TakeBallisticHit(float amount, Vector3 hitPoint, Vector3 hitNormal, Vector3 shotDirection, float knockbackImpulse)
    {
        if (bot == null || bot.IsDead || amount <= 0f) return;

        float finalDamage = isHead ? amount * 2.0f : amount;
        BallisticPool.GetOrCreate().SpawnBloodImpact(hitPoint, hitNormal, isHead, true);
        bot.ApplyDamage(finalDamage, isHead, hitPoint, hitNormal, shotDirection, knockbackImpulse);
    }
}
