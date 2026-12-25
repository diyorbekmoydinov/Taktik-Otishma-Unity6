using System;
using UnityEditor;
using UnityEngine;

public static class OptimizeProjectAssetsTool
{
    [MenuItem("SciFi Shooter/Optimizatsiya: Teksturalarni Siqish (VRAM 4x Yengil)")]
    public static void CompressResourcesTextures()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources" });
        int updatedCount = 0;

        try
        {
            AssetDatabase.StartAssetEditing();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
                if (path.IndexOf("/HUD/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("/Icons/", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool isSmallProp =
                    path.IndexOf("/CityProps/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("/MetroProps/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("/CockpitProps/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("/Weapons/", StringComparison.OrdinalIgnoreCase) >= 0;

                int targetMaxSize = isSmallProp ? 512 : 1024;
                bool changed = false;

                if (importer.maxTextureSize > targetMaxSize)
                {
                    importer.maxTextureSize = targetMaxSize;
                    changed = true;
                }
                if (importer.textureCompression != TextureImporterCompression.Compressed)
                {
                    importer.textureCompression = TextureImporterCompression.Compressed;
                    changed = true;
                }
                if (!importer.crunchedCompression)
                {
                    importer.crunchedCompression = true;
                    changed = true;
                }
                if (importer.compressionQuality != 65)
                {
                    importer.compressionQuality = 65;
                    changed = true;
                }
                if (!importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = true;
                    changed = true;
                }
                if (importer.anisoLevel != 2)
                {
                    importer.anisoLevel = 2;
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    updatedCount++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog(
            "Tekstura Optimizatsiyasi Yakunlandi",
            $"Assets/Resources ichidagi {guids.Length} ta teksturadan {updatedCount} tasi siqildi (512/1024px + Crunch + Mipmap).\nEndi VRAM sarfi va kadr qotishlari sezilarli kamayadi!",
            "OK");
    }
}
