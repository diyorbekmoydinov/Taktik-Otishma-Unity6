using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Bir tugma bilan siqilgan (LZ4HC) Windows 64-bit (.exe) Build chiqarish va Telegram (< 2 GB) uchun ZIP tayyorlash vositasi.
/// Unity tepa menyusida: O'yin -> Windows .exe Build Chiqarish (64-bit).
/// </summary>
public static class WindowsBuildTool
{
    private const string MainScenePath = "Assets/Scenes/SampleScene.unity";
    private const string BuildFolderRel = "Builds/TaktikOtishma_Win64";
    private const string ExeName = "TaktikOtishma.exe";
    private const string ZipName = "TaktikOtishma_Win64.zip";

    [MenuItem("O'yin/Build Sozlamalarini Tayyorlash (Scene + PlayerSettings)")]
    public static void ConfigureBuildSettingsMenu()
    {
        ConfigureBuildSettings();
        EditorUtility.DisplayDialog(
            "Build Sozlamalari Tayyor",
            "SampleScene Build Settings'ga ulandi va Windows 64-bit PlayerSettings (FullScreenWindow, RunInBackground) sozlandi.\n\n" +
            "Endi 'O'yin -> Windows .exe Build Chiqarish (64-bit)' tugmasini bosib LZ4HC siqilgan yengil .exe chiqarishingiz mumkin.",
            "OK");
    }

    [MenuItem("O'yin/Windows .exe Build Chiqarish (64-bit)")]
    public static void BuildWindows64()
    {
        if (!ConfigureBuildSettings())
        {
            EditorUtility.DisplayDialog("Xatolik", "Asosiy sahna topilmadi: " + MainScenePath, "OK");
            return;
        }

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outDir = Path.Combine(projectRoot, BuildFolderRel);
        Directory.CreateDirectory(outDir);
        string exePath = Path.Combine(outDir, ExeName);

        BuildPlayerOptions opts = new BuildPlayerOptions
        {
            scenes = new[] { MainScenePath },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CompressWithLz4HC
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            double sizeMb = summary.totalSize / (1024.0 * 1024.0);
            double sizeGb = sizeMb / 1024.0;
            Debug.Log($"[WindowsBuildTool] LZ4HC BUILD MUVAFFAQIYATLI: {exePath} ({sizeMb:F1} MB / {sizeGb:F2} GB, {summary.totalTime.TotalSeconds:F1}s)");
            EditorUtility.RevealInFinder(exePath);
            bool makeZip = EditorUtility.DisplayDialog(
                "Windows .exe Build Tayyor!",
                $"O'yin LZ4HC siqish bilan yig'ildi!\n\nFayl: {exePath}\nHajm: {sizeMb:F1} MB ({sizeGb:F2} GB)\nVaqt: {summary.totalTime.TotalSeconds:F1} soniya\n\n" +
                "Telegram'ga yuborish uchun hoziroq ZIP arxiv ham tayyorlaymi?",
                "Ha, ZIP tayyorla",
                "Keyinroq");
            if (makeZip)
            {
                CreateTelegramZipMenu();
            }
        }
        else
        {
            Debug.LogError($"[WindowsBuildTool] BUILD XATOSI: {summary.result} ({summary.totalErrors} xato)");
            EditorUtility.DisplayDialog(
                "Build Xatosi",
                $"Build yakunlanmadi: {summary.result}\nXatolar soni: {summary.totalErrors}\nConsole oynasini tekshiring.",
                "OK");
        }
    }

    [MenuItem("O'yin/Telegram uchun ZIP tayyorlash (< 2 GB)")]
    public static void CreateTelegramZipMenu()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outDir = Path.Combine(projectRoot, BuildFolderRel);
        if (!Directory.Exists(outDir) || !File.Exists(Path.Combine(outDir, ExeName)))
        {
            EditorUtility.DisplayDialog("Build topilmadi", "Avval 'O'yin -> Windows .exe Build Chiqarish (64-bit)' orqali o'yinni yig'ing.", "OK");
            return;
        }

        string zipPath = Path.Combine(projectRoot, "Builds", ZipName);
        if (File.Exists(zipPath)) File.Delete(zipPath);

        try
        {
            string[] allFiles = Directory.GetFiles(outDir, "*", SearchOption.AllDirectories);
            string baseFolderName = Path.GetFileName(outDir);
            using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                for (int i = 0; i < allFiles.Length; i++)
                {
                    string file = allFiles[i];
                    string relPath = file.Substring(outDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (IsDoNotShipPath(relPath))
                        continue;

                    if (i % 15 == 0 || i == allFiles.Length - 1)
                    {
                        float progress = allFiles.Length > 0 ? (float)(i + 1) / allFiles.Length : 1f;
                        EditorUtility.DisplayProgressBar("Telegram ZIP", $"Siqilmoqda ({i + 1}/{allFiles.Length}): {Path.GetFileName(file)}", progress);
                    }

                    string entryName = (baseFolderName + "/" + relPath).Replace('\\', '/');
                    archive.CreateEntryFromFile(file, entryName, System.IO.Compression.CompressionLevel.Optimal);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        FileInfo fi = new FileInfo(zipPath);
        double zipMb = fi.Length / (1024.0 * 1024.0);
        double zipGb = zipMb / 1024.0;
        string tgNote = zipGb < 1.95
            ? "Telegram bepul chegarasiga (2 GB) BEMALOL SIG'ADI!"
            : "Hajmi 2 GB ga yaqin — qayta LZ4HC Build qilib keyin ZIP qiling.";

        Debug.Log($"[WindowsBuildTool] ZIP TAYYOR: {zipPath} ({zipMb:F1} MB / {zipGb:F2} GB)");
        EditorUtility.RevealInFinder(zipPath);
        EditorUtility.DisplayDialog(
            "Telegram ZIP Tayyor!",
            $"Fayl: {zipPath}\nHajm: {zipMb:F1} MB ({zipGb:F2} GB)\n\n{tgNote}",
            "OK");
    }

    private static bool IsDoNotShipPath(string relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return false;
        string normalized = relativePath.Replace('\\', '/');
        string[] parts = normalized.Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p.IndexOf("DoNotShip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                p.IndexOf("ButDontShipItWithYourGame", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    private static bool ConfigureBuildSettings()
    {
        if (!File.Exists(MainScenePath))
        {
            Debug.LogError("[WindowsBuildTool] Sahna topilmadi: " + MainScenePath);
            return false;
        }

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainScenePath, true)
        };

        PlayerSettings.productName = "Taktik Otishma";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true;
        PlayerSettings.allowFullscreenSwitch = true;
        PlayerSettings.resizableWindow = true;

        AssetDatabase.SaveAssets();
        return true;
    }
}
