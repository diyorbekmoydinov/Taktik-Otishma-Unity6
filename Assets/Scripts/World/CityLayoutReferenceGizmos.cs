using UnityEngine;

/// <summary>
/// Unity Scene oynasida (Edit Mode) Ochiq Shaharning yo'llari, zavod sexlari,
/// Metro Bekati, Vertolyot maydoni va o'yinchi start joyini ko'rsatuvchi vizual yo'riqnoma.
/// O'yin (Game View) vaqtida nol FPS sarflaydi.
/// </summary>
public class CityLayoutReferenceGizmos : MonoBehaviour
{
    public bool showRoadGrid = true;
    public bool showKeyZones = true;

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (Application.isPlaying) return;

        const float y = 0.12f;

        if (showRoadGrid)
        {
            // Shahar chegara devori (+-420m):
            Gizmos.color = new Color(1.0f, 0.25f, 0.22f, 0.65f);
            Gizmos.DrawWireCube(new Vector3(0f, 2.5f, 0f), new Vector3(840f, 5f, 840f));

            // Markaziy shoh ko'chalar (17m kenglik):
            Gizmos.color = new Color(0.95f, 0.95f, 0.98f, 0.40f);
            Gizmos.DrawWireCube(new Vector3(0f, y, 0f), new Vector3(17f, 0.1f, 840f));
            Gizmos.DrawWireCube(new Vector3(0f, y, 0f), new Vector3(840f, 0.1f, 17f));

            // Halqa ko'chalar (+-80, +-165, +-300 — 14m kenglik):
            float[] rings = { -300f, -165f, -80f, 80f, 165f, 300f };
            Gizmos.color = new Color(0.70f, 0.78f, 0.88f, 0.30f);
            for (int i = 0; i < rings.Length; i++)
            {
                float r = rings[i];
                Gizmos.DrawWireCube(new Vector3(r, y, 0f), new Vector3(14f, 0.1f, 840f));
                Gizmos.DrawWireCube(new Vector3(0f, y, r), new Vector3(840f, 0.1f, 14f));
            }
        }

        if (showKeyZones)
        {
            // 4 ta markaziy zavod sexi (+-44, +-44):
            Gizmos.color = new Color(1.0f, 0.82f, 0.20f, 0.75f);
            Vector3[] halls =
            {
                new Vector3(-44f, 6.7f, -44f),
                new Vector3( 44f, 6.7f, -44f),
                new Vector3(-44f, 6.7f,  44f),
                new Vector3( 44f, 6.7f,  44f)
            };
            for (int i = 0; i < halls.Length; i++)
            {
                Gizmos.DrawWireCube(halls[i], new Vector3(46f, 13.5f, 48f));
            }

            // METRO BEKATI (+17.5, -96):
            Gizmos.color = new Color(0.14f, 0.94f, 1.0f, 0.95f);
            Gizmos.DrawWireCube(new Vector3(17.9f, 2.5f, -96f), new Vector3(13.4f, 5.0f, 9.6f));
            Gizmos.DrawLine(new Vector3(17.5f, 0f, -96f), new Vector3(17.5f, 30f, -96f));

            // VERTOLYOT MAYDONI (+114, +52):
            Gizmos.color = new Color(0.24f, 0.98f, 0.45f, 0.85f);
            Gizmos.DrawWireCube(new Vector3(114f, 1.5f, 52f), new Vector3(18f, 3f, 18f));

            // O'YINCHI START JOYI (0, -114):
            Gizmos.color = new Color(0.32f, 0.68f, 1.0f, 0.95f);
            Gizmos.DrawWireSphere(new Vector3(0f, 1.5f, -114f), 2.5f);

            UnityEditor.Handles.color = new Color(0.14f, 0.94f, 1.0f, 1f);
            UnityEditor.Handles.Label(new Vector3(17.5f, 7.5f, -96f), "METRO BEKATI (M)");
            UnityEditor.Handles.color = new Color(0.24f, 0.98f, 0.45f, 1f);
            UnityEditor.Handles.Label(new Vector3(114f, 5.5f, 52f), "VERTOLYOT (HELIPAD)");
            UnityEditor.Handles.color = new Color(0.32f, 0.68f, 1.0f, 1f);
            UnityEditor.Handles.Label(new Vector3(0f, 4.5f, -114f), "START (SHAHAR)");
        }
    }
#endif
}
