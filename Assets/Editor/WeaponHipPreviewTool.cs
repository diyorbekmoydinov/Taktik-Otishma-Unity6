#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// VAQTINCHALIK diagnostika (tuzatishdan keyin o'chiriladi):
/// 4 ta qurolning JORIY prefabini hip holatida (idle sample) render qiladi —
/// yuqori qator: joriy rigPos; pastki qator: rigPos + z+0.06.
/// Natija: Temp/WeaponHipPreview_sheet.png
/// </summary>
public static class WeaponHipPreviewTool
{
    private const string OutPath = "Temp/WeaponHipPreview_sheet.png";
    private const string AutoRunKey = "WeaponHipPreview_Done";
    private const int TileW = 480;
    private const int TileH = 270;

    private static readonly string[] Prefabs =
    {
        "Assets/Resources/Weapons/AK74M_New_FPS_Hands.prefab",
        "Assets/Resources/Weapons/Sniper_FPS_Hands.prefab",
        "Assets/Resources/Weapons/SMG_New_FPS_Hands.prefab",
        "Assets/Resources/Weapons/Pistol_FPS_Hands.prefab"
    };
    private static readonly string[] FbxPaths =
    {
        "Assets/Resources/Weapons/AK74M_New/source/FpsAnims.fbx",
        "Assets/Resources/Weapons/Sniper_New/source/BoltActionRifle.fbx",
        "Assets/Resources/Weapons/SMG_New/source/SmgFpsAnims.fbx",
        "Assets/Resources/Weapons/Pistol_New/source/Armpist.fbx"
    };
    private static readonly string[] IdleKeys = { "AK_Idle", "SRifle_Idle", "KDW_DPose_Idle", "FPS_Pistol_Idle" };
    private static readonly string[] Labels = { "AK-74M", "SNIPER", "SMG", "PISTOL" };

    [InitializeOnLoad]
    private static class AutoRun
    {
        static AutoRun()
        {
            EditorApplication.delayCall += TryAutoRender;
        }

        private static void TryAutoRender()
        {
            if (SessionState.GetBool(AutoRunKey, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(AutoRunKey, true);
            Render();
        }
    }

    [MenuItem("SciFi Shooter/Weapon Hip Preview Render")]
    public static void Render()
    {
        GameObject camObj = new GameObject("HipPreviewCam");
        camObj.hideFlags = HideFlags.HideAndDontSave;
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.60f, 0.68f);
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 30f;
        cam.aspect = (float)TileW / TileH;
        cam.fieldOfView = 62f;
        cam.enabled = false;

        GameObject lightObj = new GameObject("HipPreviewLight");
        lightObj.hideFlags = HideFlags.HideAndDontSave;
        Light dl = lightObj.AddComponent<Light>();
        dl.type = LightType.Directional;
        dl.intensity = 1.2f;
        lightObj.transform.rotation = Quaternion.Euler(50f, -140f, 0f);

        Texture2D sheet = new Texture2D(TileW * 4, TileH * 2, TextureFormat.RGBA32, false);
        RenderTexture rt = new RenderTexture(TileW, TileH, 24);

        try
        {
            AnimationMode.StartAnimationMode();

            for (int i = 0; i < Prefabs.Length; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs[i]);
                AnimationClip idle = FindClip(FbxPaths[i], IdleKeys[i]);
                if (prefab == null) continue;

                for (int row = 0; row < 2; row++)
                {
                    GameObject vm = Object.Instantiate(prefab);
                    vm.name = "HipPreviewVM";
                    vm.hideFlags = HideFlags.HideAndDontSave;
                    try
                    {
                        if (row == 1) vm.transform.localPosition += new Vector3(0f, -0.02f, 0.06f);

                        if (idle != null)
                        {
                            GameObject rigChild = vm.GetComponentInChildren<Animator>() != null
                                ? vm.GetComponentInChildren<Animator>().gameObject
                                : vm;
                            AnimationMode.BeginSampling();
                            AnimationMode.SampleAnimationClip(rigChild, idle, idle.length * 0.4f);
                            AnimationMode.EndSampling();
                        }

                        cam.targetTexture = rt;
                        cam.Render();
                        RenderTexture.active = rt;
                        Texture2D tile = new Texture2D(TileW, TileH, TextureFormat.RGBA32, false);
                        tile.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0);
                        tile.Apply();
                        RenderTexture.active = null;

                        int destY = (1 - row) * TileH;
                        sheet.SetPixels(i * TileW, destY, TileW, TileH, tile.GetPixels());
                        Object.DestroyImmediate(tile);
                    }
                    finally
                    {
                        Object.DestroyImmediate(vm);
                    }
                }
            }
        }
        finally
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            cam.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(camObj);
            Object.DestroyImmediate(lightObj);
        }

        sheet.Apply();
        Directory.CreateDirectory("Temp");
        File.WriteAllBytes(OutPath, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        Debug.Log($"[WeaponHipPreview] Varaq tayyor: {OutPath} (yuqori: joriy | pastki: z+0.06 y-0.02 | ustunlar: {string.Join(", ", Labels)})");
    }

    private static AnimationClip FindClip(string fbxPath, string key)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip c && c.name.EndsWith(key, System.StringComparison.OrdinalIgnoreCase))
            {
                return c;
            }
        }
        return null;
    }
}
#endif
