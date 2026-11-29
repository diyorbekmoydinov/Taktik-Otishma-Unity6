using UnityEngine;

/// <summary>
/// Nolinchi sozlash (Zero-Setup) Sci-Fi mashq maydoni va O'yinchi yuklovchisi.
/// Muhim: Update() yo'q — faqat o'yin boshlanganda 1 marta ishlaydi, FPS ga 0 yuk beradi!
/// </summary>
public static class SciFiArenaBootstrap
{
    private static Material floorMat;
    private static Material wallMat;
    private static Material crateMat;
    private static Material neonMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        floorMat = null;
        wallMat = null;
        crateMat = null;
        neonMat = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeSceneIfNeeded()
    {
        // Agar sahnada PlayerMovement allaqachon qo'yilgan bo'lsa, aralashmaymiz:
        if (Object.FindFirstObjectByType<PlayerMovement>() != null) return;

        bool hasFloor = Physics.Raycast(new Vector3(0f, 5f, -12f), Vector3.down, 25f, ~0, QueryTriggerInteraction.Ignore);
        if (!hasFloor)
        {
            BuildTrainingDeck();
        }

        CreatePlayerWithCamera();
    }

    private static void CreatePlayerWithCamera()
    {
        GameObject playerObj = new GameObject("Player");
        playerObj.transform.position = new Vector3(0f, 0.05f, -12f);

        CharacterController cc = playerObj.AddComponent<CharacterController>();
        cc.radius = 0.38f;
        cc.height = 1.8f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 45f;

        PlayerMovement movement = playerObj.AddComponent<PlayerMovement>();
        HealthComponent health = playerObj.AddComponent<HealthComponent>();
        health.destroyOnDeath = false;

        Camera cam = Camera.main;
        if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            cam = camObj.AddComponent<Camera>();
            camObj.AddComponent<AudioListener>();
        }

        cam.transform.SetParent(playerObj.transform, false);
        cam.transform.localPosition = new Vector3(0f, movement.standCamY, 0f);
        cam.transform.localRotation = Quaternion.identity;
        cam.nearClipPlane = 0.08f;
        cam.fieldOfView = 70f;
        movement.cameraTransform = cam.transform;

        if (Object.FindFirstObjectByType<MovementHintHud>() == null &&
            Object.FindFirstObjectByType<SciFiHud>() == null)
        {
            MovementHintHud hud = playerObj.AddComponent<MovementHintHud>();
            hud.playerMovement = movement;
        }
    }

    private static void BuildTrainingDeck()
    {
        EnsureSharedMaterials();

        GameObject root = new GameObject("SciFi_TrainingDeck");
        Transform parent = root.transform;

        // 1. Asosiy pol:
        CreateBox("Floor", parent, new Vector3(0f, -0.2f, 0f), new Vector3(44f, 0.4f, 44f), floorMat, true);

        // 2. 4 ta tashqi devor:
        CreateBox("Wall_North", parent, new Vector3(0f, 2.25f, 22f), new Vector3(44.6f, 4.5f, 0.6f), wallMat, true);
        CreateBox("Wall_South", parent, new Vector3(0f, 2.25f, -22f), new Vector3(44.6f, 4.5f, 0.6f), wallMat, true);
        CreateBox("Wall_East", parent, new Vector3(22f, 2.25f, 0f), new Vector3(0.6f, 4.5f, 44f), wallMat, true);
        CreateBox("Wall_West", parent, new Vector3(-22f, 2.25f, 0f), new Vector3(0.6f, 4.5f, 44f), wallMat, true);

        // 3. Markaziy yo'lak neon chiziqlari (koliderisiz — oyoqqa ilashmaydi):
        CreateBox("Neon_Lane_Left", parent, new Vector3(-2.4f, 0.015f, 1f), new Vector3(0.18f, 0.02f, 26f), neonMat, false);
        CreateBox("Neon_Lane_Right", parent, new Vector3(2.4f, 0.015f, 1f), new Vector3(0.18f, 0.02f, 26f), neonMat, false);

        // 4. Devor neon bezaklari (koliderisiz):
        CreateBox("Neon_Wall_North", parent, new Vector3(0f, 3.2f, 21.66f), new Vector3(36f, 0.14f, 0.06f), neonMat, false);
        CreateBox("Neon_Wall_South", parent, new Vector3(0f, 3.2f, -21.66f), new Vector3(36f, 0.14f, 0.06f), neonMat, false);
        CreateBox("Neon_Wall_East", parent, new Vector3(21.66f, 3.2f, 0f), new Vector3(0.06f, 0.14f, 36f), neonMat, false);
        CreateBox("Neon_Wall_West", parent, new Vector3(-21.66f, 3.2f, 0f), new Vector3(0.06f, 0.14f, 36f), neonMat, false);

        // 5. Taktik to'siq qutilari (5 ta simmetrik):
        CreateBox("Crate_Center_Left", parent, new Vector3(-4.2f, 0.7f, 6f), new Vector3(2.0f, 1.4f, 2.0f), crateMat, true);
        CreateBox("Crate_Center_Right", parent, new Vector3(4.2f, 0.7f, 6f), new Vector3(2.0f, 1.4f, 2.0f), crateMat, true);
        CreateBox("Crate_Far_Center", parent, new Vector3(0f, 0.85f, 12.5f), new Vector3(3.6f, 1.7f, 1.8f), crateMat, true);
        CreateBox("Crate_Left_Back", parent, new Vector3(-11f, 0.65f, 10f), new Vector3(2.2f, 1.3f, 2.2f), crateMat, true);
        CreateBox("Crate_Right_Back", parent, new Vector3(11f, 0.65f, 10f), new Vector3(2.2f, 1.3f, 2.2f), crateMat, true);

        // 6. Chapda Cho'kkalash (Crouch) arkasi — osti y = 1.38m:
        CreateBox("CrouchArch_PillarL", parent, new Vector3(-7.4f, 1.05f, -2f), new Vector3(0.55f, 2.1f, 1.4f), wallMat, true);
        CreateBox("CrouchArch_PillarR", parent, new Vector3(-4.6f, 1.05f, -2f), new Vector3(0.55f, 2.1f, 1.4f), wallMat, true);
        CreateBox("CrouchArch_Beam", parent, new Vector3(-6.0f, 1.73f, -2f), new Vector3(3.35f, 0.7f, 1.4f), crateMat, true);

        // 7. O'ngda Sakrash (Jump) platformasi:
        CreateBox("JumpPlat_Step", parent, new Vector3(5.2f, 0.325f, -2f), new Vector3(2.0f, 0.65f, 2.4f), crateMat, true);
        CreateBox("JumpPlat_Upper", parent, new Vector3(7.6f, 0.625f, -2f), new Vector3(2.6f, 1.25f, 2.8f), wallMat, true);
    }

    private static void EnsureSharedMaterials()
    {
        if (floorMat != null) return;

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        floorMat = CreateLitMaterial(litShader, new Color(0.118f, 0.141f, 0.180f), 0.35f, 0.45f, false);
        wallMat = CreateLitMaterial(litShader, new Color(0.169f, 0.204f, 0.259f), 0.25f, 0.40f, false);
        crateMat = CreateLitMaterial(litShader, new Color(0.231f, 0.275f, 0.341f), 0.45f, 0.50f, false);
        neonMat = CreateLitMaterial(litShader, new Color(0.133f, 0.902f, 1.0f), 0.1f, 0.8f, true);
    }

    private static Material CreateLitMaterial(Shader shader, Color baseColor, float metallic, float smoothness, bool emissive)
    {
        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emissive && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.2f, 1.8f, 2.2f));
        }

        return mat;
    }

    private static void CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.isStatic = true;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = scale;

        if (!keepCollider)
        {
            Collider col = obj.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
        }

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
    }
}
