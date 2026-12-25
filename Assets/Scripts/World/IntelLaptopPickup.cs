using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Kichik qo'shimcha missiya: 3 ta Maxfiy Noutbuk (Intel) yig'ish.
/// Har biri topilganda +25 Qalqon, 3/3 yig'ilganda +50 Qalqon bonus beradi.
/// </summary>
public class IntelLaptopPickup : MonoBehaviour
{
    private static int collectedCount;
    private static int totalCount = 5;
    private static string toastText;
    private static float toastTimer;
    private static Texture2D solidTex;
    private static GUIStyle promptStyle;
    private static GUIStyle toastStyle;

    private bool collected;
    private Transform playerTransform;
    private Transform lidTransform;
    private bool isFocused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        collectedCount = 0;
        toastText = null;
        toastTimer = 0f;
        solidTex = null;
        promptStyle = null;
        toastStyle = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoSpawn()
    {
        if (FindAnyObjectByType<IntelLaptopPickup>() != null) return;

        GameObject root = new GameObject("IntelMission_Root");
        // Zone 2 (Security), Zone 3 (Skybridge), Zone 4 (HQ Hall), Zone 5 (Rooftop), Zone 6 (Underground Base)
        SpawnLaptop(root.transform, new Vector3(11.5f, 1.05f, 82f), "Intel_Laptop_1");
        SpawnLaptop(root.transform, new Vector3(-4.2f, 1.05f, 148f), "Intel_Laptop_2");
        SpawnLaptop(root.transform, new Vector3(9.5f, 1.05f, 206f), "Intel_Laptop_3");
        SpawnLaptop(root.transform, new Vector3(14.5f, 1.05f, 272f), "Intel_Laptop_4");
        SpawnLaptop(root.transform, new Vector3(-18.5f, -8.95f, 412f), "Intel_Laptop_5");
    }

    private static void SpawnLaptop(Transform parent, Vector3 pos, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        GameObject laptopPrefab = RealisticPropHelper.LoadFirstAvailable(
            "CityProps/PH/classic_laptop/classic_laptop_1k",
            "CityProps/Mint/open-laptop-computer");

        if (laptopPrefab != null)
        {
            GameObject realLaptop = RealisticPropHelper.SpawnFittedByMaxDim(
                go.transform,
                "LaptopModel",
                laptopPrefab,
                0.48f,
                Vector3.zero,
                0f,
                worldSpace: false,
                groundBottom: true,
                alignLongestHorizontalToZ: false,
                addBoxCollider: false);

            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "IntelSignalBeacon";
            beacon.transform.SetParent(go.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            beacon.transform.localScale = Vector3.one * 0.045f;
            Destroy(beacon.GetComponent<Collider>());
            Renderer bRend = beacon.GetComponent<Renderer>();
            if (bRend != null)
            {
                bRend.material.color = new Color(0.10f, 0.85f, 1.0f);
                bRend.material.EnableKeyword("_EMISSION");
                bRend.material.SetColor("_EmissionColor", new Color(0.15f, 0.85f, 1.0f) * 2.1f);
            }

            IntelLaptopPickup realPickup = go.AddComponent<IntelLaptopPickup>();
            realPickup.lidTransform = realLaptop != null ? realLaptop.transform : beacon.transform;
            return;
        }

        // Noutbuk asosi (fallback)
        GameObject baseObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseObj.transform.SetParent(go.transform, false);
        baseObj.transform.localScale = new Vector3(0.42f, 0.03f, 0.30f);
        Destroy(baseObj.GetComponent<Collider>());
        Renderer baseRend = baseObj.GetComponent<Renderer>();
        if (baseRend != null) baseRend.material.color = new Color(0.14f, 0.16f, 0.20f);

        // Noutbuk ekrani (yorqin moviy)
        GameObject lidObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lidObj.transform.SetParent(go.transform, false);
        lidObj.transform.localPosition = new Vector3(0f, 0.13f, 0.14f);
        lidObj.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
        lidObj.transform.localScale = new Vector3(0.40f, 0.26f, 0.02f);
        Destroy(lidObj.GetComponent<Collider>());
        Renderer lidRend = lidObj.GetComponent<Renderer>();
        if (lidRend != null)
        {
            lidRend.material.color = new Color(0.10f, 0.85f, 1.0f);
            lidRend.material.EnableKeyword("_EMISSION");
            lidRend.material.SetColor("_EmissionColor", new Color(0.15f, 0.85f, 1.0f) * 1.8f);
        }

        IntelLaptopPickup pickup = go.AddComponent<IntelLaptopPickup>();
        pickup.lidTransform = lidObj.transform;
    }

    void Update()
    {
        if (toastTimer > 0f) toastTimer -= Time.deltaTime;
        if (collected) return;

        transform.Rotate(Vector3.up, 38f * Time.deltaTime, Space.World);

        if (playerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null)
            {
                playerTransform = pm.transform;
            }
            return;
        }

        float distSq = (playerTransform.position - transform.position).sqrMagnitude;
        isFocused = distSq <= 3.0f * 3.0f;

        if (isFocused && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            Collect();
        }
    }

    private void Collect()
    {
        collected = true;
        isFocused = false;
        collectedCount++;

        if (ArenaMatchManager.Instance != null)
        {
            float bonus = collectedCount >= totalCount ? 50f : 25f;
            ArenaMatchManager.Instance.HealLocalPlayer(0f, bonus);
        }

        toastText = collectedCount >= totalCount
            ? $"BARCHA MAXFIY MA'LUMOTLAR TOPILDI ({collectedCount}/{totalCount})! (+50 QALQON)"
            : $"MAXFIY MA'LUMOT TOPILDI: {collectedCount}/{totalCount} (+25 QALQON)";
        toastTimer = 3.5f;

        gameObject.SetActive(false);
    }

    void OnGUI()
    {
        // Ekrandagi ortiqcha matnli promptlar o'chirilgan (TacticalMinimapHud / ThinArrowHud ishlatiladi).
    }
}
