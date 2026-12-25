using UnityEngine;

public enum WeaponId
{
    None = 0,
    M16A3 = 1,
    AK74M = 2,
    M4DMR = 3,
    TacticalKnife = 4,
    ACR = 5,
    Saiga = 6,
    SniperRifle = 7,
    TacticalPistol = 8,
    Smg = 9
}

public enum WeaponCategory
{
    Empty,
    Firearm,
    Melee
}

/// <summary>
/// Universal qurol pasporti (Zero-GC struct): nomi, zarari, otish tezligi, prefab yo'llari va qo'lda turish koordinatalari.
/// </summary>
public readonly struct WeaponSpec
{
    public readonly WeaponId Id;
    public readonly string DisplayName;
    public readonly string ShortName;
    public readonly WeaponCategory Category;
    public readonly string PrefabResourcePath;
    public readonly string FpsViewmodelPath;
    public readonly bool IsAutomatic;
    public readonly float Damage;
    public readonly float FireRate;
    public readonly float Range;
    public readonly int MagSize;
    public readonly float ReloadDuration;
    public readonly float AdsFov;
    public readonly float RecoilKickZ;
    public readonly float RecoilPitch;
    public readonly float FirePitchMin;
    public readonly float FirePitchMax;
    public readonly float FireVolume;
    public readonly float SpeedMultiplier;
    public readonly Vector3 HipLocalPos;
    public readonly Vector3 HipLocalEuler;
    public readonly Vector3 SprintLocalPos;
    public readonly Vector3 SprintLocalEuler;
    public readonly bool UseLeftHandGrip;
    public readonly int PelletsPerShot;
    public readonly float SpreadDegrees;

    public WeaponSpec(
        WeaponId id,
        string displayName,
        string shortName,
        WeaponCategory category,
        string prefabResourcePath,
        string fpsViewmodelPath,
        bool isAutomatic,
        float damage,
        float fireRate,
        float range,
        int magSize,
        float reloadDuration,
        float adsFov,
        float recoilKickZ,
        float recoilPitch,
        float firePitchMin,
        float firePitchMax,
        float fireVolume,
        float speedMultiplier,
        Vector3 hipLocalPos,
        Vector3 hipLocalEuler,
        Vector3 sprintLocalPos,
        Vector3 sprintLocalEuler,
        bool useLeftHandGrip,
        int pelletsPerShot,
        float spreadDegrees)
    {
        Id = id;
        DisplayName = displayName;
        ShortName = shortName;
        Category = category;
        PrefabResourcePath = prefabResourcePath;
        FpsViewmodelPath = fpsViewmodelPath;
        IsAutomatic = isAutomatic;
        Damage = damage;
        FireRate = fireRate;
        Range = range;
        MagSize = magSize;
        ReloadDuration = reloadDuration;
        AdsFov = adsFov;
        RecoilKickZ = recoilKickZ;
        RecoilPitch = recoilPitch;
        FirePitchMin = firePitchMin;
        FirePitchMax = firePitchMax;
        FireVolume = fireVolume;
        SpeedMultiplier = speedMultiplier;
        HipLocalPos = hipLocalPos;
        HipLocalEuler = hipLocalEuler;
        SprintLocalPos = sprintLocalPos;
        SprintLocalEuler = sprintLocalEuler;
        UseLeftHandGrip = useLeftHandGrip;
        PelletsPerShot = pelletsPerShot;
        SpreadDegrees = spreadDegrees;
    }
}

public static class WeaponCatalog
{
    private static readonly WeaponSpec EmptySpec = new WeaponSpec(
        WeaponId.None, "BO'SH QO'L", "QO'L", WeaponCategory.Empty, string.Empty, string.Empty,
        false, 0f, 1f, 0f, 0, 0f, 70f, 0f, 0f, 1f, 1f, 0f, 1.16f,
        Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, false, 1, 0f);

    private static readonly WeaponSpec M16A3Spec = new WeaponSpec(
        WeaponId.M16A3, "M4 AUTO", "M4", WeaponCategory.Firearm, "Weapons/M16A3_Weapon", "Weapons/M16A3_FPS_Hands",
        true, 28f, 10.5f, 180f, 30, 1.25f, 44f, 0.032f, 1.4f, 0.96f, 1.05f, 0.85f, 1.0f,
        new Vector3(0.11f, -0.175f, 0.23f), Vector3.zero,
        new Vector3(0.05f, -0.10f, 0.21f), new Vector3(-34f, -40f, 14f), true, 1, 0f);

    private static readonly WeaponSpec AK74MSpec = new WeaponSpec(
        WeaponId.AK74M, "AK-74M AUTO", "AK-74M", WeaponCategory.Firearm, "Weapons/AK74M_New_Weapon", "Weapons/AK74M_New_FPS_Hands",
        true, 34f, 9.2f, 195f, 30, 1.30f, 49f, 0.038f, 1.65f, 0.86f, 0.95f, 0.88f, 1.0f,
        Vector3.zero, Vector3.zero,
        new Vector3(0.03f, -0.05f, 0.02f), new Vector3(10f, -18f, 5f), true, 1, 0f);

    private static readonly WeaponSpec M4DMRSpec = new WeaponSpec(
        WeaponId.M4DMR, "M4 DMR", "M4 DMR", WeaponCategory.Firearm, "Weapons/M4DMR_Weapon", "Weapons/ACR_FPS_Hands",
        false, 52f, 4.2f, 220f, 15, 1.35f, 34f, 0.045f, 2.1f, 0.82f, 0.88f, 0.90f, 0.98f,
        new Vector3(0.11f, -0.175f, 0.23f), Vector3.zero,
        new Vector3(0.05f, -0.10f, 0.21f), new Vector3(-34f, -40f, 14f), true, 1, 0f);

    private static readonly WeaponSpec TacticalKnifeSpec = new WeaponSpec(
        WeaponId.TacticalKnife, "TAKTIK PICHOQ", "PICHOQ", WeaponCategory.Melee, "Weapons/TacticalKnife_Weapon", "Weapons/Knife_FPS_Hands",
        false, 75f, 1.65f, 2.5f, 0, 0f, 70f, 0f, 0f, 0.94f, 1.06f, 0.92f, 1.12f,
        new Vector3(0.16f, -0.19f, 0.34f), new Vector3(-18f, -24f, 14f),
        new Vector3(0.18f, -0.21f, 0.30f), new Vector3(-12f, -34f, 20f), false, 1, 0f);

    private static readonly WeaponSpec AcrSpec = new WeaponSpec(
        WeaponId.ACR, "ACR SILENCED", "ACR", WeaponCategory.Firearm, "Weapons/ACR_Weapon", "Weapons/ACR_FPS_Hands",
        true, 30f, 10.5f, 195f, 30, 1.15f, 36f, 0.028f, 1.25f, 0.93f, 1.00f, 0.88f, 1.0f,
        Vector3.zero, Vector3.zero,
        new Vector3(0.03f, -0.04f, 0.02f), new Vector3(8f, -16f, 4f), true, 1, 0f);

    private static readonly WeaponSpec SaigaSpec = new WeaponSpec(
        WeaponId.Saiga, "SAIGA-12", "SAIGA-12", WeaponCategory.Firearm, "Weapons/Saiga_Weapon", "Weapons/Saiga_FPS_Hands",
        false, 22f, 3.6f, 65f, 8, 1.35f, 52f, 0.055f, 2.6f, 0.95f, 1.04f, 0.98f, 0.99f,
        Vector3.zero, Vector3.zero,
        new Vector3(0.04f, -0.06f, 0.02f), new Vector3(12f, -24f, 6f), true, 6, 3.6f);

    private static readonly WeaponSpec SniperRifleSpec = new WeaponSpec(
        WeaponId.SniperRifle, "BOLT SNIPER", "SNIPER", WeaponCategory.Firearm, "Weapons/Sniper_Weapon", "Weapons/Sniper_FPS_Hands",
        false, 118f, 1.15f, 320f, 5, 1.55f, 15f, 0.065f, 3.2f, 0.72f, 0.78f, 1.0f, 0.94f,
        Vector3.zero, Vector3.zero,
        new Vector3(0.04f, -0.06f, 0.02f), new Vector3(12f, -22f, 6f), true, 1, 0f);

    private static readonly WeaponSpec TacticalPistolSpec = new WeaponSpec(
        WeaponId.TacticalPistol, "TAKTIK PISTOLET", "PISTOL", WeaponCategory.Firearm, "Weapons/Pistol_Weapon", "Weapons/Pistol_FPS_Hands",
        false, 36f, 6.8f, 120f, 15, 0.90f, 50f, 0.022f, 1.1f, 1.06f, 1.14f, 0.80f, 1.08f,
        Vector3.zero, Vector3.zero,
        new Vector3(0.03f, -0.05f, 0.02f), new Vector3(14f, -12f, 4f), true, 1, 0f);

    private static readonly WeaponSpec SmgSpec = new WeaponSpec(
        WeaponId.Smg, "SST-30 SMG AUTO", "SMG", WeaponCategory.Firearm, "Weapons/SMG_New_Weapon", "Weapons/SMG_New_FPS_Hands",
        true, 24f, 12.5f, 120f, 32, 1.10f, 40f, 0.026f, 1.15f, 0.98f, 1.08f, 0.82f, 1.04f,
        Vector3.zero, Vector3.zero,
        new Vector3(0.03f, -0.05f, 0.02f), new Vector3(10f, -16f, 5f), true, 1, 0f);

    public static WeaponSpec Get(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.M16A3: return M16A3Spec;
            case WeaponId.AK74M: return AK74MSpec;
            case WeaponId.M4DMR: return M4DMRSpec;
            case WeaponId.TacticalKnife: return TacticalKnifeSpec;
            case WeaponId.ACR: return AcrSpec;
            case WeaponId.Saiga: return SaigaSpec;
            case WeaponId.SniperRifle: return SniperRifleSpec;
            case WeaponId.TacticalPistol: return TacticalPistolSpec;
            case WeaponId.Smg: return SmgSpec;
            default: return EmptySpec;
        }
    }
}
