using UnityEngine;

/// <summary>
/// Zarba qabul qila oladigan barcha obyektlar (nishon, robot, dron, portlovchi bochka) uchun yagona interfeys.
/// </summary>
public interface IDamageable
{
    void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal);
}
