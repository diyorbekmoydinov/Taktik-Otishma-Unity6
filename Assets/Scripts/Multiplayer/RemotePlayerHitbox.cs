using UnityEngine;

/// <summary>
/// Tarmoq o'yinchisining tana yoki bosh Hitbox qismi (Headshot uchun 2x zarar).
/// </summary>
public class RemotePlayerHitbox : MonoBehaviour, IDamageable
{
    public int ownerPlayerId;
    public bool isHead;
    public RemoteSoldierAvatar avatar;

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (avatar != null && avatar.IsDead) return;
        if (amount <= 0f) return;

        float finalDamage = isHead ? amount * 2.0f : amount;
        BallisticPool.GetOrCreate().SpawnBloodImpact(hitPoint, hitNormal, isHead, true);
        ArenaMatchManager.Instance?.ReportLocalShotHit(ownerPlayerId, finalDamage, isHead, hitPoint);
    }
}
