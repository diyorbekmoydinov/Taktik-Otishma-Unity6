using UnityEngine;

/// <summary>
/// Nolinchi sozlash (Zero-Setup) 96x96m Sci-Fi Angar maydoni va O'yinchi yuklovchisi.
/// Muhim: Update() yo'q — faqat o'yin boshlanganda 1 marta ishlaydi, FPS ga 0 yuk beradi!
/// </summary>
public static class SciFiArenaBootstrap
{
    private static Material floorMat;
    private static Material wallMat;
    private static Material crateMat;
    private static Material neonMat;
    private static Material accentMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        floorMat = null;
        wallMat = null;
        crateMat = null;
        neonMat = null;
        accentMat = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeSceneIfNeeded()
    {
        // Agar sahnada PlayerMovement allaqachon qo'yilgan bo'lsa, aralashmaymiz:
        if (Object.FindFirstObjectByType<PlayerMovement>() != null) return;

        Vector3 spawnPos = new Vector3(0f, 0.05f, -34f);
        bool hasFloor = Physics.Raycast(new Vector3(0f, 5f, -34f), Vector3.down, 25f, ~0, QueryTriggerInteraction.Ignore);
        if (!hasFloor)
        {
            BuildTrainingDeck();
        }

        CreatePlayerWithCamera(spawnPos);
    }

    private static void CreatePlayerWithCamera(Vector3 spawnPos)
    {
        GameObject playerObj = new GameObject("Player");
        playerObj.transform.position = spawnPos;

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

        SciFiPlayerBody body = playerObj.AddComponent<SciFiPlayerBody>();
        PlayerCameraRig camRig = playerObj.AddComponent<PlayerCameraRig>();
        camRig.movement = movement;
        camRig.cameraTransform = cam.transform;
        camRig.startInThirdPerson = true;
        camRig.SetBodyRenderers(body.BodyRenderers);

        if (Object.FindFirstObjectByType<MovementHintHud>() == null &&
            Object.FindFirstObjectByType<SciFiHud>() == null)
        {
            MovementHintHud hud = playerObj.AddComponent<MovementHintHud>();
            hud.playerMovement = movement;
            hud.cameraRig = camRig;
        }
    }

    private static void BuildTrainingDeck()
    {
        EnsureSharedMaterials();

        GameObject root = new GameObject("SciFi_TrainingDeck");
        Transform parent = root.transform;

        // 1. Asosiy keng 96x96m pol:
        CreateBox("Floor", parent, new Vector3(0f, -0.2f, 0f), new Vector3(96f, 0.4f, 96f), floorMat, true);

        // 2. 4 ta tashqi devor va burchak ustunlari:
        CreateBox("Wall_North", parent, new Vector3(0f, 3.25f, 48f), new Vector3(96.6f, 6.5f, 0.8f), wallMat, true);
        CreateBox("Wall_South", parent, new Vector3(0f, 3.25f, -48f), new Vector3(96.6f, 6.5f, 0.8f), wallMat, true);
        CreateBox("Wall_East", parent, new Vector3(48f, 3.25f, 0f), new Vector3(0.8f, 6.5f, 96f), wallMat, true);
        CreateBox("Wall_West", parent, new Vector3(-48f, 3.25f, 0f), new Vector3(0.8f, 6.5f, 96f), wallMat, true);

        CreateBox("Pillar_NE", parent, new Vector3(46.5f, 3.3f, 46.5f), new Vector3(2.8f, 6.6f, 2.8f), crateMat, true);
        CreateBox("Pillar_NW", parent, new Vector3(-46.5f, 3.3f, 46.5f), new Vector3(2.8f, 6.6f, 2.8f), crateMat, true);
        CreateBox("Pillar_SE", parent, new Vector3(46.5f, 3.3f, -46.5f), new Vector3(2.8f, 6.6f, 2.8f), crateMat, true);
        CreateBox("Pillar_SW", parent, new Vector3(-46.5f, 3.3f, -46.5f), new Vector3(2.8f, 6.6f, 2.8f), crateMat, true);

        // 3. Markaziy neon uchish yo'lagi (koliderisiz):
        CreateBox("Neon_Lane_Left", parent, new Vector3(-3.2f, 0.015f, -4f), new Vector3(0.22f, 0.02f, 68f), neonMat, false);
        CreateBox("Neon_Lane_Right", parent, new Vector3(3.2f, 0.015f, -4f), new Vector3(0.22f, 0.02f, 68f), neonMat, false);

        // 4. Devor neon bezaklari (koliderisiz):
        CreateBox("Neon_Wall_North", parent, new Vector3(0f, 4.6f, 47.55f), new Vector3(86f, 0.16f, 0.08f), neonMat, false);
        CreateBox("Neon_Wall_South", parent, new Vector3(0f, 4.6f, -47.55f), new Vector3(86f, 0.16f, 0.08f), neonMat, false);
        CreateBox("Neon_Wall_East", parent, new Vector3(47.55f, 4.6f, 0f), new Vector3(0.08f, 0.16f, 86f), neonMat, false);
        CreateBox("Neon_Wall_West", parent, new Vector3(-47.55f, 4.6f, 0f), new Vector3(0.08f, 0.16f, 86f), neonMat, false);

        // 5. Markaziy qo'mondonlik ko'prigi (Rampalar bilan):
        CreateBox("Overpass_Deck", parent, new Vector3(0f, 2.2f, 14f), new Vector3(14f, 0.4f, 6.5f), wallMat, true);
        CreateBox("Overpass_PillarL", parent, new Vector3(-6.4f, 1.0f, 14f), new Vector3(0.8f, 2.0f, 5.8f), crateMat, true);
        CreateBox("Overpass_PillarR", parent, new Vector3(6.4f, 1.0f, 14f), new Vector3(0.8f, 2.0f, 5.8f), crateMat, true);
        CreateBox("Overpass_Neon_Front", parent, new Vector3(0f, 2.2f, 10.7f), new Vector3(14f, 0.12f, 0.08f), neonMat, false);
        CreateBox("Overpass_Neon_Back", parent, new Vector3(0f, 2.2f, 17.3f), new Vector3(14f, 0.12f, 0.08f), neonMat, false);
        CreateBox("Overpass_RampL", parent, new Vector3(-10.96f, 1.06f, 14f), new Vector3(8.45f, 0.3f, 4.2f), crateMat, true, Quaternion.Euler(0f, 0f, 16.7f));
        CreateBox("Overpass_RampR", parent, new Vector3(10.96f, 1.06f, 14f), new Vector3(8.45f, 0.3f, 4.2f), crateMat, true, Quaternion.Euler(0f, 0f, -16.7f));

        // 6. Chap qanot — Keng Cho'kkalash (Crouch) tonneli (osti y = 1.38m):
        CreateBox("CrouchTunnel_PillarL", parent, new Vector3(-17.1f, 1.1f, -10f), new Vector3(0.7f, 2.2f, 4.2f), wallMat, true);
        CreateBox("CrouchTunnel_PillarR", parent, new Vector3(-12.9f, 1.1f, -10f), new Vector3(0.7f, 2.2f, 4.2f), wallMat, true);
        CreateBox("CrouchTunnel_Beam", parent, new Vector3(-15f, 1.79f, -10f), new Vector3(4.9f, 0.82f, 4.2f), crateMat, true);
        CreateBox("CrouchTunnel_AmberTrim", parent, new Vector3(-15f, 1.44f, -12.14f), new Vector3(4.9f, 0.10f, 0.08f), accentMat, false);

        // 7. O'ng qanot — 3 bosqichli Sakrash (Parkour) platformalari:
        CreateBox("JumpPlat_Step1", parent, new Vector3(12.5f, 0.325f, -10f), new Vector3(2.6f, 0.65f, 3.2f), crateMat, true);
        CreateBox("JumpPlat_Step2", parent, new Vector3(15.8f, 0.675f, -10f), new Vector3(3.0f, 1.35f, 3.4f), wallMat, true);
        CreateBox("JumpPlat_Step3", parent, new Vector3(19.6f, 1.05f, -10f), new Vector3(3.6f, 2.10f, 3.8f), crateMat, true);
        CreateBox("JumpPlat_AmberTrim", parent, new Vector3(19.6f, 2.06f, -11.94f), new Vector3(3.6f, 0.08f, 0.08f), accentMat, false);

        // 8. Taktik to'siqlar (yaqin, o'rta va uzoq masofalar uchun):
        CreateBox("Cover_Near_L", parent, new Vector3(-6.5f, 0.75f, -16f), new Vector3(2.8f, 1.5f, 2.2f), crateMat, true);
        CreateBox("Cover_Near_R", parent, new Vector3(6.5f, 0.75f, -16f), new Vector3(2.8f, 1.5f, 2.2f), crateMat, true);
        CreateBox("Cover_Mid_L", parent, new Vector3(-8.5f, 0.90f, 0f), new Vector3(3.4f, 1.8f, 2.2f), crateMat, true);
        CreateBox("Cover_Mid_R", parent, new Vector3(8.5f, 0.90f, 0f), new Vector3(3.4f, 1.8f, 2.2f), crateMat, true);
        CreateBox("Cover_Far_L", parent, new Vector3(-18f, 1.0f, 24f), new Vector3(4.0f, 2.0f, 2.4f), crateMat, true);
        CreateBox("Cover_Far_R", parent, new Vector3(18f, 1.0f, 24f), new Vector3(4.0f, 2.0f, 2.4f), crateMat, true);
        CreateBox("Cover_Back_L", parent, new Vector3(-6f, 1.1f, 32f), new Vector3(4.2f, 2.2f, 2.0f), crateMat, true);
        CreateBox("Cover_Back_R", parent, new Vector3(6f, 1.1f, 32f), new Vector3(4.2f, 2.2f, 2.0f), crateMat, true);
    }

    private static void EnsureSharedMaterials()
    {
        if (floorMat != null) return;

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        floorMat = CreateLitMaterial(litShader, new Color(0.118f, 0.141f, 0.180f), 0.35f, 0.45f, false, Color.black);
        wallMat = CreateLitMaterial(litShader, new Color(0.169f, 0.204f, 0.259f), 0.25f, 0.40f, false, Color.black);
        crateMat = CreateLitMaterial(litShader, new Color(0.231f, 0.275f, 0.341f), 0.45f, 0.50f, false, Color.black);
        neonMat = CreateLitMaterial(litShader, new Color(0.133f, 0.902f, 1.0f), 0.1f, 0.8f, true, new Color(0.2f, 1.8f, 2.2f));
        accentMat = CreateLitMaterial(litShader, new Color(1.0f, 0.58f, 0.18f), 0.1f, 0.8f, true, new Color(2.0f, 0.9f, 0.15f));
    }

    private static Material CreateLitMaterial(Shader shader, Color baseColor, float metallic, float smoothness, bool emissive, Color emissionColor)
    {
        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emissive && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
        }

        return mat;
    }

    private static void CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider)
    {
        CreateBox(name, parent, pos, scale, mat, keepCollider, Quaternion.identity);
    }

    private static void CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider, Quaternion rotation)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.isStatic = true;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rotation;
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
