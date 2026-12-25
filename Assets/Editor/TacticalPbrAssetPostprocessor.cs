using UnityEditor;

/// <summary>
/// Yangi yuklangan M67 Granata va Darwin Auto-Cannon pushka PBR teksturalarini
/// avtomatik ravishda to'g'ri NormalMap va Crunch siqish (< 2 GB build) rejimiga sozlaydi.
/// </summary>
public sealed class TacticalPbrAssetPostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (string.IsNullOrEmpty(assetPath)) return;
        string path = assetPath.Replace('\\', '/');
        bool isGrenadeTex = path.IndexOf("Assets/Resources/Weapons/Grenade/Textures/", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool isTurretTex = path.IndexOf("Assets/Resources/Turrets/Textures/", System.StringComparison.OrdinalIgnoreCase) >= 0;
        if (!isGrenadeTex && !isTurretTex) return;

        TextureImporter importer = assetImporter as TextureImporter;
        if (importer == null) return;

        string lower = path.ToLowerInvariant();
        bool isNormal = lower.Contains("_normal.") || lower.Contains("normal.");
        bool isLinearMask = lower.Contains("metalsmooth") || lower.Contains("_ao.") || lower.Contains("metallic") || lower.Contains("rough");

        importer.maxTextureSize = isGrenadeTex ? 512 : 1024;
        importer.textureCompression = TextureImporterCompression.Compressed;

        if (isNormal)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.sRGBTexture = false;
            importer.crunchedCompression = false;
        }
        else
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = !isLinearMask;
            importer.crunchedCompression = true;
            importer.compressionQuality = 70;
        }
    }
}
