using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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
    private static Material doorMat;
    private static Material doorTrimMat;
    private static Material whiteCyanMat;
    public static GameObject TrainingDeckRoot { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        floorMat = null;
        wallMat = null;
        crateMat = null;
        neonMat = null;
        accentMat = null;
        doorMat = null;
        doorTrimMat = null;
        whiteCyanMat = null;
        TrainingDeckRoot = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeSceneIfNeeded()
    {
        // VSync 60->30->20 FPS sakrashlarini oldini olish uchun vSyncCount=0, faqat 60 FPS cheklovi:
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;

        // Agar sahnada PlayerMovement yoki UnifiedSoldierController (Personaj Sinov) bo'lsa, aralashmaymiz:
        if (Object.FindAnyObjectByType<PlayerMovement>() != null) return;
        if (Object.FindAnyObjectByType<UnifiedSoldierController>() != null) return;

        HideTemplateSceneObjects();
        Vector3 spawnPos = new Vector3(0f, 0.05f, -84f);
        bool hasFloor = Physics.Raycast(new Vector3(0f, 5f, -84f), Vector3.down, 25f, ~0, QueryTriggerInteraction.Ignore);
        if (!hasFloor)
        {
            BuildTrainingDeck();
        }

        CreatePlayerWithCamera(spawnPos);
    }

    private static void HideTemplateSceneObjects()
    {
        UnityEngine.SceneManagement.Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return;

        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject go = roots[i];
            if (go == null || !go.activeSelf) continue;
            string n = go.name;
            if (n == "Geometry" || n == "BackgroundMesh" || n == "Platform" ||
                n == "SamplesSpotlight" || n == "Lighting" || n == "Adaptive Probe Volume" ||
                n == "Reflection Probe" || n == "graund" || n == "Plane")
            {
                go.SetActive(false);
            }
        }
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
        cc.skinWidth = 0.04f;

        PlayerMovement movement = playerObj.AddComponent<PlayerMovement>();
        movement.ManageCursorLock = false;
        HealthComponent health = playerObj.AddComponent<HealthComponent>();
        health.destroyOnDeath = false;

        Camera cam = Camera.main;
        if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            cam = camObj.AddComponent<Camera>();
            camObj.AddComponent<AudioListener>();
        }

        cam.transform.SetParent(null);
        cam.nearClipPlane = 0.08f;
        cam.fieldOfView = 62f;
        movement.cameraTransform = cam.transform;

        TronEnvironmentBuilder.ApplyTronAtmosphereAndLighting(cam);

        PlayerCameraRig camRig = playerObj.AddComponent<PlayerCameraRig>();
        camRig.movement = movement;
        camRig.cameraTransform = cam.transform;

        SciFiWeapon tpsWeaponRef = null;
        GameObject soldierPrefab = Resources.Load<GameObject>("Player/SoldierVisual");
        if (soldierPrefab != null)
        {
            GameObject visualObj = Object.Instantiate(soldierPrefab, playerObj.transform);
            visualObj.name = "SoldierVisual";
            visualObj.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            visualObj.transform.localRotation = Quaternion.identity;
            visualObj.transform.localScale = Vector3.one;

            WeaponHandMount handMount = visualObj.GetComponent<WeaponHandMount>();
            movement.weaponMount = handMount;
            camRig.tpsWeaponMount = handMount;

            PlayerAnimatorBridge animBridge = playerObj.AddComponent<PlayerAnimatorBridge>();
            animBridge.movement = movement;
            animBridge.animator = visualObj.GetComponentInChildren<Animator>();

            Renderer[] bodyRenderers = visualObj.GetComponentsInChildren<Renderer>(true);
            camRig.SetBodyRenderers(bodyRenderers);

            GameObject akPrefab = Resources.Load<GameObject>("Weapons/AK74M_Weapon");
            if (akPrefab != null)
            {
                GameObject akObj = Object.Instantiate(akPrefab);
                akObj.name = "AK74M";

                SciFiWeapon weapon = akObj.GetComponent<SciFiWeapon>();
                if (weapon == null) weapon = akObj.AddComponent<SciFiWeapon>();
                weapon.weaponName = "AK-74M";
                weapon.attachedToCharacterHand = true;
                weapon.playerCamera = cam;
                weapon.laserColor = new Color(1.0f, 0.72f, 0.25f, 1f);
                tpsWeaponRef = weapon;

                Transform muzzle = akObj.transform.Find("MuzzlePoint");
                if (muzzle != null) weapon.muzzlePoint = muzzle;

                if (handMount != null)
                {
                    handMount.EquipWeapon(akObj.transform);
                }
            }
        }
        else
        {
            SciFiPlayerBody body = playerObj.AddComponent<SciFiPlayerBody>();
            camRig.SetBodyRenderers(body.BodyRenderers);
        }

        FpsWeaponController fpsWeapon = null;

        bool hasMultiPack = Resources.Load<GameObject>("Weapons/ACR_FPS_Hands") != null ||
                            Resources.Load<GameObject>("Weapons/Saiga_FPS_Hands") != null ||
                            Resources.Load<GameObject>("Weapons/M16A3_FPS_Hands") != null;

        if (hasMultiPack)
        {
            GameObject hubObj = new GameObject("FpsWeaponHub");
            hubObj.transform.SetParent(cam.transform, false);
            hubObj.transform.localPosition = Vector3.zero;
            hubObj.transform.localRotation = Quaternion.identity;

            fpsWeapon = hubObj.AddComponent<FpsWeaponController>();
            fpsWeapon.UsesMultiViewmodelMode = true;
            fpsWeapon.playerCamera = cam;
            fpsWeapon.playerMovement = movement;
            fpsWeapon.ReinitializeLoadout();

            camRig.fpsHandsRoot = hubObj;
            camRig.fpsWeapon = fpsWeapon;
            camRig.startInFirstPerson = true;
            camRig.lockFirstPerson = true;
            movement.fpsWeapon = fpsWeapon;
            movement.IsFirstPersonMode = true;
            BallisticPool.GetOrCreate();
        }
        else
        {
            camRig.startInFirstPerson = false;
            movement.IsFirstPersonMode = false;
        }

        DoorInteractionController doorCtrl = playerObj.AddComponent<DoorInteractionController>();
        doorCtrl.playerCamera = cam;
        doorCtrl.fpsWeapon = fpsWeapon;

        PlayerFlashlightController flashCtrl = playerObj.AddComponent<PlayerFlashlightController>();
        flashCtrl.playerCamera = cam;

        AmmoScavengeController scavengeCtrl = playerObj.AddComponent<AmmoScavengeController>();
        scavengeCtrl.playerCamera = cam;
        scavengeCtrl.fpsWeapon = fpsWeapon;
        scavengeCtrl.doorInteraction = doorCtrl;

        if (Object.FindAnyObjectByType<MovementHintHud>() == null &&
            Object.FindAnyObjectByType<SciFiHud>() == null)
        {
            MovementHintHud hud = playerObj.AddComponent<MovementHintHud>();
            hud.playerMovement = movement;
            hud.cameraRig = camRig;
            hud.fpsWeapon = fpsWeapon;
            hud.doorInteraction = doorCtrl;
            hud.ammoScavenge = scavengeCtrl;
        }

        if (Object.FindAnyObjectByType<ArenaMatchManager>() == null)
        {
            GameObject netRoot = new GameObject("ArenaMultiplayerRoot");
            ArenaNetSession netSession = netRoot.AddComponent<ArenaNetSession>();
            ArenaMatchManager matchMgr = netRoot.AddComponent<ArenaMatchManager>();
            matchMgr.session = netSession;
            matchMgr.localMovement = movement;
            matchMgr.localHealth = health;
            matchMgr.cameraRig = camRig;
            matchMgr.fpsWeapon = fpsWeapon;
            matchMgr.tpsWeapon = tpsWeaponRef;

            ArenaLobbyHud lobbyHud = netRoot.AddComponent<ArenaLobbyHud>();
            lobbyHud.matchManager = matchMgr;
            lobbyHud.netSession = netSession;
        }
    }

    private static void BuildTrainingDeck()
    {
        EnsureSharedMaterials();

        GameObject root = new GameObject("SciFi_TrainingDeck");
        TrainingDeckRoot = root;
        Transform parent = root.transform;
        List<GameObject> staticBatch = new List<GameObject>(96);

        // 1. Kengaytirilgan ulkan 184x204m zamonaviy harbiy aviabaza va mashg'ulot maydoni poli:
        staticBatch.Add(CreateBox("Floor", parent, new Vector3(0f, -0.2f, 0f), new Vector3(184f, 0.4f, 204f), floorMat, true));

        // 2. 4 ta tashqi temir-beton perimetr devorlari (X=+-92m, Z=+-102m) va burchak ustunlari:
        staticBatch.Add(CreateBox("Wall_North", parent, new Vector3(0f, 3.8f, 102f), new Vector3(184.8f, 7.6f, 0.9f), wallMat, true));
        staticBatch.Add(CreateBox("Wall_South", parent, new Vector3(0f, 3.8f, -102f), new Vector3(184.8f, 7.6f, 0.9f), wallMat, true));
        staticBatch.Add(CreateBox("Wall_East", parent, new Vector3(92f, 3.8f, 0f), new Vector3(0.9f, 7.6f, 204f), wallMat, true));
        staticBatch.Add(CreateBox("Wall_West", parent, new Vector3(-92f, 3.8f, 0f), new Vector3(0.9f, 7.6f, 204f), wallMat, true));

        staticBatch.Add(CreateBox("Pillar_NE", parent, new Vector3(90.4f, 3.85f, 100.4f), new Vector3(3.2f, 7.7f, 3.2f), crateMat, true));
        staticBatch.Add(CreateBox("Pillar_NW", parent, new Vector3(-90.4f, 3.85f, 100.4f), new Vector3(3.2f, 7.7f, 3.2f), crateMat, true));
        staticBatch.Add(CreateBox("Pillar_SE", parent, new Vector3(90.4f, 3.85f, -100.4f), new Vector3(3.2f, 7.7f, 3.2f), crateMat, true));
        staticBatch.Add(CreateBox("Pillar_SW", parent, new Vector3(-90.4f, 3.85f, -100.4f), new Vector3(3.2f, 7.7f, 3.2f), crateMat, true));

        // 3. Taktik yo'lak belgilari (sariq-qora ogohlantirish chiziqlari, koliderisiz va soyasiz):
        staticBatch.Add(CreateBox("Neon_Lane_Left", parent, new Vector3(-4.5f, 0.010f, -2f), new Vector3(0.28f, 0.014f, 174f), accentMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("Neon_Lane_Right", parent, new Vector3(4.5f, 0.010f, -2f), new Vector3(0.28f, 0.014f, 174f), accentMat, false, Quaternion.identity, false));

        // 4. Devor po'lat karniz bezaklari va shimoldagi og'ir Angar Darvoza Fermasi:
        staticBatch.Add(CreateBox("Neon_Wall_North", parent, new Vector3(0f, 5.6f, 101.52f), new Vector3(174f, 0.22f, 0.14f), neonMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("Neon_Wall_South", parent, new Vector3(0f, 5.6f, -101.52f), new Vector3(174f, 0.22f, 0.14f), neonMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("Neon_Wall_East", parent, new Vector3(91.52f, 5.6f, 0f), new Vector3(0.14f, 0.22f, 192f), neonMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("Neon_Wall_West", parent, new Vector3(-91.52f, 5.6f, 0f), new Vector3(0.14f, 0.22f, 192f), neonMat, false, Quaternion.identity, false));

        staticBatch.Add(CreateBox("HangarPortal_PierL", parent, new Vector3(-16.5f, 6.2f, 97.5f), new Vector3(1.3f, 12.4f, 1.5f), doorMat, true));
        staticBatch.Add(CreateBox("HangarPortal_PierR", parent, new Vector3(16.5f, 6.2f, 97.5f), new Vector3(1.3f, 12.4f, 1.5f), doorMat, true));
        staticBatch.Add(CreateBox("HangarPortal_LowerChord", parent, new Vector3(0f, 8.8f, 97.5f), new Vector3(34.2f, 0.65f, 1.2f), neonMat, false));
        staticBatch.Add(CreateBox("HangarPortal_TopChord", parent, new Vector3(0f, 12.2f, 97.5f), new Vector3(34.4f, 0.72f, 1.3f), neonMat, false));
        for (int b = -4; b <= 4; b++)
        {
            float bx = b * 3.65f;
            float tilt = (b % 2 == 0) ? 34f : -34f;
            staticBatch.Add(CreateBox("HangarPortal_Strut_" + (b + 4), parent, new Vector3(bx, 10.5f, 97.5f), new Vector3(0.30f, 3.75f, 0.35f), doorTrimMat, false, Quaternion.Euler(0f, 0f, tilt)));
        }

        // 5. Kengaytirilgan Markaziy Qo'mondonlik Ko'prigi (Z = +18m, ikki tomonlama rampa):
        staticBatch.Add(CreateBox("Overpass_Deck", parent, new Vector3(0f, 2.2f, 18f), new Vector3(18f, 0.42f, 7.6f), wallMat, true));
        staticBatch.Add(CreateBox("Overpass_PillarL", parent, new Vector3(-8.4f, 1.0f, 18f), new Vector3(0.9f, 2.0f, 6.8f), crateMat, true));
        staticBatch.Add(CreateBox("Overpass_PillarR", parent, new Vector3(8.4f, 1.0f, 18f), new Vector3(0.9f, 2.0f, 6.8f), crateMat, true));
        staticBatch.Add(CreateBox("Overpass_Neon_Front", parent, new Vector3(0f, 2.2f, 14.15f), new Vector3(18f, 0.14f, 0.10f), neonMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("Overpass_Neon_Back", parent, new Vector3(0f, 2.2f, 21.85f), new Vector3(18f, 0.14f, 0.10f), neonMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("Overpass_RampL", parent, new Vector3(-12.96f, 1.06f, 18f), new Vector3(8.45f, 0.3f, 4.8f), crateMat, true, Quaternion.Euler(0f, 0f, 16.7f)));
        staticBatch.Add(CreateBox("Overpass_RampR", parent, new Vector3(12.96f, 1.06f, 18f), new Vector3(8.45f, 0.3f, 4.8f), crateMat, true, Quaternion.Euler(0f, 0f, -16.7f)));

        // 6. Janubiy-G'arbiy To'siq Yo'lagi — Keng Cho'kkalash (Crouch) tonneli (Z = -36m):
        staticBatch.Add(CreateBox("CrouchTunnel_PillarL", parent, new Vector3(-22.1f, 1.1f, -36f), new Vector3(0.75f, 2.2f, 4.6f), wallMat, true));
        staticBatch.Add(CreateBox("CrouchTunnel_PillarR", parent, new Vector3(-17.9f, 1.1f, -36f), new Vector3(0.75f, 2.2f, 4.6f), wallMat, true));
        staticBatch.Add(CreateBox("CrouchTunnel_Beam", parent, new Vector3(-20f, 1.79f, -36f), new Vector3(5.0f, 0.82f, 4.6f), crateMat, true));
        staticBatch.Add(CreateBox("CrouchTunnel_AmberTrim", parent, new Vector3(-20f, 1.44f, -38.34f), new Vector3(5.0f, 0.10f, 0.08f), accentMat, false, Quaternion.identity, false));

        // 7. Janubiy-Sharqiy To'siq Yo'lagi — 3 bosqichli Sakrash (Parkour) platformalari (Z = -36m):
        staticBatch.Add(CreateBox("JumpPlat_Step1", parent, new Vector3(16.5f, 0.325f, -36f), new Vector3(2.8f, 0.65f, 3.6f), crateMat, true));
        staticBatch.Add(CreateBox("JumpPlat_Step2", parent, new Vector3(20.0f, 0.675f, -36f), new Vector3(3.2f, 1.35f, 3.8f), wallMat, true));
        staticBatch.Add(CreateBox("JumpPlat_Step3", parent, new Vector3(24.0f, 1.05f, -36f), new Vector3(3.8f, 2.10f, 4.2f), crateMat, true));
        staticBatch.Add(CreateBox("JumpPlat_AmberTrim", parent, new Vector3(24.0f, 2.06f, -38.14f), new Vector3(3.8f, 0.08f, 0.08f), accentMat, false, Quaternion.identity, false));

        // 8. OLDINGI TO'SIQ CHIZIG'I (Z = -54..-20m — o'yinchi avval to'siqlardan o'tib, ortida gaplashib turgan askarlarga chiqadi!):
        BuildRealisticCoverCluster(
            parent, "Breach_Front_L", new Vector3(-8.5f, 0f, -52f), 10f, staticBatch,
            new Vector3(3.4f, 1.5f, 2.2f), crateMat, true);
        BuildRealisticCoverCluster(
            parent, "Breach_Front_R", new Vector3(8.5f, 0f, -52f), -10f, staticBatch,
            new Vector3(3.4f, 1.5f, 2.2f), crateMat, true);
        SpawnHangarRealOrFallback(
            parent, "Breach_Container_C", new Vector3(0f, 0f, -42f), new Vector3(6.2f, 2.55f, 2.55f), 4f,
            staticBatch, crateMat,
            "CityProps/Mint/shipping-container", "CityProps/Mint/construction-site-office-container");
        BuildRealisticCoverCluster(
            parent, "Cover_Near_L", new Vector3(-12f, 0f, -32f), 12f, staticBatch,
            new Vector3(3.4f, 1.65f, 2.2f), crateMat, true);
        BuildRealisticCoverCluster(
            parent, "Cover_Near_R", new Vector3(12f, 0f, -32f), -12f, staticBatch,
            new Vector3(3.4f, 1.65f, 2.2f), crateMat, true);
        SpawnHangarRealOrFallback(
            parent, "Breach_Container_W", new Vector3(-26f, 0f, -20f), new Vector3(6.0f, 2.55f, 2.55f), 16f,
            staticBatch, crateMat,
            "CityProps/Mint/shipping-container", "CityProps/PH/old_military_crate/old_military_crate_1k");
        SpawnHangarRealOrFallback(
            parent, "Breach_Container_E", new Vector3(26f, 0f, -20f), new Vector3(6.0f, 2.55f, 2.55f), -16f,
            staticBatch, crateMat,
            "CityProps/Mint/shipping-container", "CityProps/PH/old_military_crate/old_military_crate_1k");

        // O'rta va shimoliy jangovar maydon to'siqlari (Z = -4..+56m):
        BuildRealisticCoverCluster(
            parent, "Cover_Mid_L", new Vector3(-11f, 0f, -4f), 14f, staticBatch,
            new Vector3(3.8f, 1.75f, 2.2f), crateMat, false);
        BuildRealisticCoverCluster(
            parent, "Cover_Mid_R", new Vector3(11f, 0f, -4f), -14f, staticBatch,
            new Vector3(3.8f, 1.75f, 2.2f), crateMat, false);

        SpawnHangarRealOrFallback(
            parent, "Cover_Far_L", new Vector3(-30f, 0f, 34f), new Vector3(6.2f, 2.6f, 2.55f), 14f,
            staticBatch, crateMat,
            "CityProps/Mint/shipping-container", "CityProps/PH/old_military_crate/old_military_crate_1k");
        SpawnHangarRealOrFallback(
            parent, "Cover_Far_R", new Vector3(30f, 0f, 34f), new Vector3(6.2f, 2.6f, 2.55f), -14f,
            staticBatch, crateMat,
            "CityProps/Mint/shipping-container", "CityProps/PH/old_military_crate/old_military_crate_1k");

        GameObject apcPrefab = RealisticPropHelper.LoadFirstAvailable("Vehicles/CityCars/armored-personnel-carrier");
        if (apcPrefab != null)
        {
            RealisticPropHelper.SpawnFittedVehicleByLength(
                parent, "Cover_Back_L_APC", apcPrefab, 8.6f,
                new Vector3(-15f, 0f, 48f), 152f,
                worldSpace: true, addBoxCollider: true, maxColliderHeight: 3.0f);
        }
        else
        {
            SpawnHangarRealOrFallback(
                parent, "Cover_Back_L", new Vector3(-15f, 0f, 48f), new Vector3(5.2f, 2.35f, 2.4f), 165f,
                staticBatch, crateMat,
                "CityProps/Mint/shipping-container");
        }
        GameObject armyTruck = RealisticPropHelper.LoadFirstAvailable("Vehicles/CityCars/army-cargo-truck", "Vehicles/ExtraCars/ural-4320_soviet-army_truck");
        if (armyTruck != null)
        {
            RealisticPropHelper.SpawnFittedVehicleByLength(
                parent, "Cover_Back_R_Truck", armyTruck, 8.4f,
                new Vector3(15f, 0f, 48f), -154f,
                worldSpace: true, addBoxCollider: true, maxColliderHeight: 3.1f);
        }
        else
        {
            SpawnHangarRealOrFallback(
                parent, "Cover_Back_R", new Vector3(15f, 0f, 48f), new Vector3(5.2f, 2.35f, 2.4f), -168f,
                staticBatch, crateMat,
                "CityProps/Mint/shipping-container", "CityProps/PH/old_military_crate/old_military_crate_1k");
        }

        PopulateHangarEquipment(parent);

        // 9. 4 ta mustahkam harbiy xona ([E] tugmasi bilan ochiladigan pnevmatik eshiklar):
        BuildTacticalRoom(
            parent, "Room_West", new Vector3(-48f, 0f, 8f), new Vector3(10.0f, 3.6f, 9.0f),
            hasSouthDoor: true, southDoorOffset: 0f,
            hasEastDoor: true, eastDoorOffset: 0f,
            hasWestDoor: false, westDoorOffset: 0f,
            interiorCrateLocalPos: new Vector3(0f, 0.65f, 3.2f), staticBatch);

        BuildTacticalRoom(
            parent, "Room_East", new Vector3(48f, 0f, 8f), new Vector3(10.0f, 3.6f, 9.0f),
            hasSouthDoor: true, southDoorOffset: 0f,
            hasEastDoor: false, eastDoorOffset: 0f,
            hasWestDoor: true, westDoorOffset: 0f,
            interiorCrateLocalPos: new Vector3(0f, 0.65f, 3.2f), staticBatch);

        BuildTacticalRoom(
            parent, "Room_North", new Vector3(0f, 0f, 69f), new Vector3(12.0f, 3.6f, 8.0f),
            hasSouthDoor: true, southDoorOffset: 0f,
            hasEastDoor: false, eastDoorOffset: 0f,
            hasWestDoor: false, westDoorOffset: 0f,
            interiorCrateLocalPos: new Vector3(0f, 0.65f, 2.6f), staticBatch);

        BuildTacticalRoom(
            parent, "Room_NorthEast", new Vector3(46f, 0f, 54f), new Vector3(10.0f, 3.6f, 8.6f),
            hasSouthDoor: true, southDoorOffset: 0f,
            hasEastDoor: false, eastDoorOffset: 0f,
            hasWestDoor: true, westDoorOffset: 0f,
            interiorCrateLocalPos: new Vector3(0f, 0.65f, 2.8f), staticBatch);

        TronEnvironmentBuilder.CombineStaticBatchSafely(staticBatch, root);

        // Tashqi muhit, osmon, kunduzgi yoritish va 100% HAQIQIY 3D zamonaviy osmono'par binolar:
        TronEnvironmentBuilder.DecorateTronArena(parent, floorMat, crateMat, neonMat, accentMat, whiteCyanMat);
    }

    private static void BuildTacticalRoom(
        Transform parent,
        string roomName,
        Vector3 center,
        Vector3 size,
        bool hasSouthDoor,
        float southDoorOffset,
        bool hasEastDoor,
        float eastDoorOffset,
        bool hasWestDoor,
        float westDoorOffset,
        Vector3 interiorCrateLocalPos,
        List<GameObject> staticBatch)
    {
        GameObject roomObj = new GameObject(roomName);
        roomObj.transform.SetParent(parent, false);
        roomObj.transform.localPosition = center;
        Transform rt = roomObj.transform;

        const float wallThick = 0.40f;
        const float doorWidth = 1.80f;
        const float doorHeight = 2.55f;
        float halfX = size.x * 0.5f;
        float halfZ = size.z * 0.5f;
        float wallH = size.y;

        // Tom (Roof) va 4 burchak ustunlari:
        staticBatch.Add(CreateBox("Roof", rt, new Vector3(0f, wallH + 0.15f, 0f), new Vector3(size.x + wallThick, 0.30f, size.z + wallThick), wallMat, true));
        staticBatch.Add(CreateBox("Corner_NE", rt, new Vector3(halfX, wallH * 0.5f, halfZ), new Vector3(wallThick + 0.04f, wallH + 0.02f, wallThick + 0.04f), crateMat, true));
        staticBatch.Add(CreateBox("Corner_NW", rt, new Vector3(-halfX, wallH * 0.5f, halfZ), new Vector3(wallThick + 0.04f, wallH + 0.02f, wallThick + 0.04f), crateMat, true));
        staticBatch.Add(CreateBox("Corner_SE", rt, new Vector3(halfX, wallH * 0.5f, -halfZ), new Vector3(wallThick + 0.04f, wallH + 0.02f, wallThick + 0.04f), crateMat, true));
        staticBatch.Add(CreateBox("Corner_SW", rt, new Vector3(-halfX, wallH * 0.5f, -halfZ), new Vector3(wallThick + 0.04f, wallH + 0.02f, wallThick + 0.04f), crateMat, true));

        // Shimoliy devor (doim yopiq):
        staticBatch.Add(CreateBox("Wall_N", rt, new Vector3(0f, wallH * 0.5f, halfZ), new Vector3(size.x, wallH, wallThick), wallMat, true));
        staticBatch.Add(CreateBox("Trim_N", rt, new Vector3(0f, wallH - 0.35f, halfZ - 0.22f), new Vector3(size.x - 0.6f, 0.10f, 0.06f), neonMat, false, Quaternion.identity, false));

        // Janubiy devor:
        BuildWallWithOptionalDoor(
            rt, "Wall_S", size.x, wallH, wallThick, doorWidth, doorHeight,
            new Vector3(0f, 0f, -halfZ), Quaternion.Euler(0f, 180f, 0f), hasSouthDoor, southDoorOffset, staticBatch);

        // Sharqiy devor:
        BuildWallWithOptionalDoor(
            rt, "Wall_E", size.z, wallH, wallThick, doorWidth, doorHeight,
            new Vector3(halfX, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), hasEastDoor, eastDoorOffset, staticBatch);

        // G'arbiy devor:
        BuildWallWithOptionalDoor(
            rt, "Wall_W", size.z, wallH, wallThick, doorWidth, doorHeight,
            new Vector3(-halfX, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), hasWestDoor, westDoorOffset, staticBatch);

        // Xona ichidagi haqiqiy taktik jihozlar (stol, noutbuk, ratsiya, aptechka, javon, o't o'chirgich):
        GameObject deskPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/metal_office_desk/metal_office_desk_1k");
        if (deskPrefab != null)
        {
            GameObject deskObj = RealisticPropHelper.SpawnFittedHorizontal(
                rt, "InteriorDesk", deskPrefab,
                new Vector3(1.9f, 0.92f, 1.0f),
                new Vector3(interiorCrateLocalPos.x, 0f, interiorCrateLocalPos.z),
                0f, worldSpace: false, groundBottom: true, uniformScale: true,
                alignLongestHorizontalToZ: false, addBoxCollider: true);

            float deskTopY = 0.78f;
            if (deskObj != null && TronEnvironmentBuilder.TryComputeExactBounds(deskObj, out Bounds deskBounds))
            {
                deskTopY = Mathf.Clamp(deskBounds.max.y - rt.position.y, 0.55f, 1.15f);
            }

            GameObject laptop = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/classic_laptop/classic_laptop_1k", "CityProps/Mint/open-laptop-computer");
            if (laptop != null)
            {
                RealisticPropHelper.SpawnFittedByMaxDim(rt, "DeskLaptop", laptop, 0.44f, new Vector3(interiorCrateLocalPos.x - 0.35f, deskTopY, interiorCrateLocalPos.z), 12f, worldSpace: false, groundBottom: true);
            }
            GameObject radio = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/walkie-talkie");
            if (radio != null)
            {
                RealisticPropHelper.SpawnFittedByMaxDim(rt, "DeskRadio", radio, 0.25f, new Vector3(interiorCrateLocalPos.x + 0.35f, deskTopY, interiorCrateLocalPos.z + 0.1f), -28f, worldSpace: false, groundBottom: true);
            }
        }
        else
        {
            staticBatch.Add(CreateBox("InteriorCrate", rt, interiorCrateLocalPos, new Vector3(2.2f, 1.3f, 1.1f), crateMat, true));
        }

        GameObject shelfPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/steel_frame_shelves_01/steel_frame_shelves_01_1k", "CityProps/PH/worn_metal_rack/worn_metal_rack_1k");
        if (shelfPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                rt, "InteriorShelf", shelfPrefab,
                new Vector3(1.5f, 2.1f, 0.65f),
                new Vector3(halfX - 0.75f, 0f, halfZ - 1.2f),
                -90f, worldSpace: false, groundBottom: true, uniformScale: true,
                alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject medPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/medical_box/medical_box_1k", "CityProps/Mint/camping-first-aid-kit");
        if (medPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(rt, "RoomMedkit", medPrefab, 0.42f, new Vector3(-halfX + 0.8f, 0f, halfZ - 0.9f), 22f, worldSpace: false, groundBottom: true);
        }

        GameObject extPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/korean_fire_extinguisher_01/korean_fire_extinguisher_01_1k");
        if (extPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(rt, "RoomFireExt", extPrefab, 0.85f, new Vector3(halfX - 0.65f, 0f, -halfZ + 0.65f), -35f, worldSpace: false, groundBottom: true);
        }

        GameObject lockerPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-storage-locker");
        if (lockerPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(rt, "RoomLocker", lockerPrefab, new Vector3(0.95f, 2.05f, 0.70f), new Vector3(-halfX + 0.72f, 0f, 0f), 90f, worldSpace: false, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject supplyBoxPrefab = RealisticPropHelper.LoadFirstAvailable("MetroProps/sci-fi-supply-box", "CityProps/PH/ammo_box/ammo_box_1k");
        if (supplyBoxPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(rt, "RoomSupplyBox", supplyBoxPrefab, 0.72f, new Vector3(-halfX + 0.85f, 0f, -halfZ + 0.85f), 14f, worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject lampPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/mounted_fluorescent_lights/mounted_fluorescent_lights_1k", "CityProps/PH/caged_hanging_light/caged_hanging_light_1k");
        if (lampPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(rt, "RoomCeilingFixture", lampPrefab, 1.6f, new Vector3(0f, wallH - 0.22f, 0f), 0f, worldSpace: false, groundBottom: false, alignLongestHorizontalToZ: false);
        }
    }

    private static void BuildRealisticCoverCluster(
        Transform parent,
        string name,
        Vector3 groundPos,
        float yawDeg,
        List<GameObject> staticBatch,
        Vector3 fallbackSize,
        Material fallbackMat,
        bool isNearCluster)
    {
        GameObject primaryPrefab = isNearCluster
            ? RealisticPropHelper.LoadFirstAvailable("CityProps/PH/concrete_road_barrier_02/concrete_road_barrier_02_1k", "CityProps/PH/concrete_road_barrier/concrete_road_barrier_1k", "CityProps/PH/wooden_military_crate/wooden_military_crate_1k")
            : RealisticPropHelper.LoadFirstAvailable("CityProps/PH/old_military_crate/old_military_crate_1k", "CityProps/PH/wooden_military_crate/wooden_military_crate_1k");

        if (primaryPrefab == null)
        {
            staticBatch.Add(CreateBox(name, parent, new Vector3(groundPos.x, fallbackSize.y * 0.5f, groundPos.z), fallbackSize, fallbackMat, true));
            return;
        }

        GameObject cluster = new GameObject(name);
        cluster.transform.SetParent(parent, false);
        cluster.transform.position = groundPos;
        cluster.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        RealisticPropHelper.SpawnFittedHorizontal(
            cluster.transform, "MainCover", primaryPrefab,
            new Vector3(fallbackSize.x, fallbackSize.y, fallbackSize.z * 0.62f),
            new Vector3(0f, 0f, -0.35f), 90f,
            worldSpace: false, groundBottom: true, uniformScale: true,
            alignLongestHorizontalToZ: true, addBoxCollider: true);

        GameObject secondaryPrefab = isNearCluster
            ? RealisticPropHelper.LoadFirstAvailable("CityProps/PH/wooden_military_crate/wooden_military_crate_1k", "CityProps/PH/ammo_box/ammo_box_1k")
            : RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/striped-road-barricade", "CityProps/PH/Barrel_02/Barrel_02_1k");
        if (secondaryPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                cluster.transform, "SideCover", secondaryPrefab,
                new Vector3(1.5f, 1.15f, 1.1f),
                new Vector3(0.55f, 0f, 0.55f), 25f,
                worldSpace: false, groundBottom: true, uniformScale: true,
                alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject drumPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/Barrel_02/Barrel_02_1k", "CityProps/Mint/red-oil-drum");
        if (drumPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(
                cluster.transform, "CoverDrum", drumPrefab, 1.05f,
                new Vector3(-1.05f, 0f, 0.45f), 32f,
                worldSpace: false, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
    }

    private static void SpawnHangarRealOrFallback(
        Transform parent,
        string name,
        Vector3 groundPos,
        Vector3 targetSize,
        float yawDeg,
        List<GameObject> staticBatch,
        Material fallbackMat,
        params string[] prefabPaths)
    {
        GameObject prefab = RealisticPropHelper.LoadFirstAvailable(prefabPaths);
        if (prefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                parent, name, prefab, targetSize, groundPos, yawDeg,
                worldSpace: true, groundBottom: true, uniformScale: true,
                alignLongestHorizontalToZ: true, addBoxCollider: true);
        }
        else
        {
            staticBatch.Add(CreateBox(name, parent, new Vector3(groundPos.x, targetSize.y * 0.5f, groundPos.z), targetSize, fallbackMat, true));
        }
    }

    private static void PopulateHangarEquipment(Transform parent)
    {
        GameObject eqRoot = new GameObject("Hangar_RealisticEquipment");
        eqRoot.transform.SetParent(parent, false);
        Transform eq = eqRoot.transform;

        GameObject forklift = RealisticPropHelper.LoadFirstAvailable("CityProps/Real/forklift");
        if (forklift != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Forklift_W", forklift, new Vector3(2.4f, 2.3f, 3.2f), new Vector3(-32f, 0f, -34f), 35f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Forklift_E", forklift, new Vector3(2.4f, 2.3f, 3.2f), new Vector3(34f, 0f, -34f), -145f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject pallet = RealisticPropHelper.LoadFirstAvailable("CityProps/Real/pallet_with_boxes", "CityProps/PH/wooden_military_crate/wooden_military_crate_1k");
        if (pallet != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Pallet_NW", pallet, new Vector3(1.8f, 1.45f, 1.5f), new Vector3(-25f, 0f, 25f), 18f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Pallet_NE", pallet, new Vector3(1.8f, 1.45f, 1.5f), new Vector3(25f, 0f, 25f), -22f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Pallet_SW", pallet, new Vector3(1.8f, 1.45f, 1.5f), new Vector3(-28f, 0f, -15f), 64f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject weldCart = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/portable_welding_cart/portable_welding_cart_1k");
        if (weldCart != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_WeldingCart", weldCart, 1.35f, new Vector3(-38f, 0f, 12f), 24f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject storageCart = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/industrial_storage_cart/industrial_storage_cart_1k");
        if (storageCart != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_StorageCart", storageCart, 1.65f, new Vector3(38f, 0f, -26f), -32f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject toolChest = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/metal_tool_chest/metal_tool_chest_1k");
        if (toolChest != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_ToolChest", toolChest, 1.35f, new Vector3(-36f, 0f, 16f), 85f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject rack = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/worn_metal_rack/worn_metal_rack_1k", "CityProps/PH/steel_frame_shelves_01/steel_frame_shelves_01_1k");
        if (rack != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_SupplyRack", rack, new Vector3(2.2f, 2.2f, 0.9f), new Vector3(36f, 0f, 16f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject wetSign = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/WetFloorSign_01/WetFloorSign_01_1k");
        if (wetSign != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_WetSign_W", wetSign, 0.78f, new Vector3(-23.5f, 0f, -4f), 25f, worldSpace: true, groundBottom: true);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_WetSign_E", wetSign, 0.78f, new Vector3(23.5f, 0f, -4f), -25f, worldSpace: true, groundBottom: true);
        }

        GameObject jeep = RealisticPropHelper.LoadFirstAvailable("Vehicles/CityCars/military-utility-4x4", "Vehicles/ExtraCars/ural-4320_soviet-army_truck");
        if (jeep != null)
        {
            RealisticPropHelper.SpawnFittedVehicleByLength(
                eq, "Hangar_Tactical4x4", jeep, 5.9f,
                new Vector3(-39.5f, 0f, -26f), 22f,
                worldSpace: true, addBoxCollider: true, maxColliderHeight: 2.7f);
        }

        // Ko'prik (Overpass Deck y = 2.4m) ustidagi qo'mondonlik stoli va real harbiy ratsiya:
        GameObject cmdTable = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/metal_office_desk/metal_office_desk_1k", "MetroProps/sci-fi-command-table");
        if (cmdTable != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Overpass_CommandTable", cmdTable, new Vector3(2.8f, 1.15f, 1.6f), new Vector3(0f, 2.4f, 18f), 180f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject cmdRadio = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/vintage_radio_transceiver/vintage_radio_transceiver_1k", "CityProps/PH/classic_laptop/classic_laptop_1k");
        if (cmdRadio != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Overpass_CommandRadio", cmdRadio, 0.65f, new Vector3(0f, 3.32f, 18f), 180f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        GameObject ctrlPanel = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/power_box_01/power_box_01_1k", "MetroProps/sci-fi-control-panel");
        if (ctrlPanel != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Overpass_ConsoleL", ctrlPanel, 1.35f, new Vector3(-5.2f, 2.4f, 19.6f), 180f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        // Kengaytirilgan Arena aviabaza qanotlariga haqiqiy 3D harbiy qiruvchi samolyot, jangovar vertolyot, ombor va minoralar:
        GameObject stealthJet = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/stealth-fighter-jet");
        if (stealthJet != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_StealthFighterJet", stealthJet, new Vector3(13.5f, 4.5f, 18.5f), new Vector3(-68f, 0f, -24f), 55f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }
        GameObject attackHeli = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/attack-helicopter");
        if (attackHeli != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_AttackHeli", attackHeli, new Vector3(12f, 4.6f, 16f), new Vector3(68f, 0f, -24f), -55f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }
        GameObject transHeli = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/military-transport-helicopter");
        if (transHeli != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_TransportHeli", transHeli, new Vector3(13f, 5.2f, 19f), new Vector3(-66f, 0f, 78f), 140f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: true, addBoxCollider: true);
        }

        GameObject metalWarehouse = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/industrial-metal-warehouse", "CityReal/Industrial/abandoned-warehouse-building");
        if (metalWarehouse != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_RealWarehouse_NW", metalWarehouse, new Vector3(24f, 10f, 18f), new Vector3(-72f, 0f, 44f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_RealWarehouse_NE", metalWarehouse, new Vector3(24f, 10f, 18f), new Vector3(72f, 0f, 80f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject quonset = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/quonset-hut-garage");
        if (quonset != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_RealQuonset_SW", quonset, new Vector3(14f, 5.8f, 19f), new Vector3(-72f, 0f, -72f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_RealQuonset_SE", quonset, new Vector3(14f, 5.8f, 19f), new Vector3(72f, 0f, -72f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject ctrlTower = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/airport-control-tower");
        if (ctrlTower != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Arena_WatchTower_NW", ctrlTower, 18f, new Vector3(-80f, 0f, 90f), 135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Arena_WatchTower_NE", ctrlTower, 18f, new Vector3(80f, 0f, 90f), -135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject sandbag = RealisticPropHelper.LoadFirstAvailable("MetroProps/sandbag-wall-barricade");
        if (sandbag != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_BreachSandbag_L", sandbag, new Vector3(3.6f, 1.15f, 1.15f), new Vector3(-16f, 0f, -14f), 12f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_BreachSandbag_R", sandbag, new Vector3(3.6f, 1.15f, 1.15f), new Vector3(16f, 0f, -14f), -12f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_NorthSandbag_L", sandbag, new Vector3(3.6f, 1.15f, 1.15f), new Vector3(-18f, 0f, 36f), 170f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_NorthSandbag_R", sandbag, new Vector3(3.6f, 1.15f, 1.15f), new Vector3(18f, 0f, 36f), -170f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        // Angar tashqi devorlari (X=+-92m, Z=+-102m) bo'ylab haqiqiy rolikli yuk darvozalari, projektor minoralari va fotogrammetriya PBR jihozlari:
        GameObject shutterDoor = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/rollershutter_door/rollershutter_door_1k");
        if (shutterDoor != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_BayDoor_W", shutterDoor, new Vector3(5.6f, 4.4f, 1.0f), new Vector3(-91.45f, 0f, 34f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_BayDoor_E", shutterDoor, new Vector3(5.6f, 4.4f, 1.0f), new Vector3(91.45f, 0f, 34f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_BayDoor_N", shutterDoor, new Vector3(5.8f, 4.4f, 1.0f), new Vector3(-30f, 0f, 101.45f), 180f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_BayDoor_N2", shutterDoor, new Vector3(5.8f, 4.4f, 1.0f), new Vector3(30f, 0f, 101.45f), 180f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }

        GameObject secLight = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/security_light/security_light_1k");
        if (secLight != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_SecLight_N", secLight, 0.55f, new Vector3(0f, 4.4f, 101.35f), 180f, worldSpace: true, groundBottom: false, alignLongestHorizontalToZ: false);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_SecLight_S", secLight, 0.55f, new Vector3(0f, 4.4f, -101.35f), 0f, worldSpace: true, groundBottom: false, alignLongestHorizontalToZ: false);
        }

        GameObject lightTower = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/flood_lights/flood_lights_1k", "CityProps/Mint/portable-light-tower");
        if (lightTower != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_LightTower_NW", lightTower, 3.8f, new Vector3(-42f, 0f, 66f), 135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_LightTower_NE", lightTower, 3.8f, new Vector3(36f, 0f, 68f), -135f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject searchLight = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/portable_searchlight/portable_searchlight_1k");
        if (searchLight != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_Searchlight_SW", searchLight, 1.95f, new Vector3(-28f, 0f, -58f), 32f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_Searchlight_SE", searchLight, 1.95f, new Vector3(28f, 0f, -58f), -32f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject scaffold = RealisticPropHelper.LoadFirstAvailable("CityProps/Mint/steel-scaffolding-section");
        if (scaffold != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Scaffold_W", scaffold, new Vector3(2.6f, 4.8f, 2.2f), new Vector3(-88.5f, 0f, -12f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Scaffold_E", scaffold, new Vector3(2.6f, 4.8f, 2.2f), new Vector3(88.5f, 0f, -12f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        // O'yinchoq sariq robot o'rniga haqiqiy Poly Haven PBR harbiy kompressor va generator:
        GameObject milCompressor = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/old_military_compressor/old_military_compressor_1k", "CityProps/PH/portable_generator/portable_generator_1k");
        if (milCompressor != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_MilitaryCompressor", milCompressor, 2.45f, new Vector3(60f, 0f, 36f), -140f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject gen = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/portable_generator/portable_generator_1k", "MetroProps/sci-fi-power-generator");
        if (gen != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_PowerGen", gen, 2.15f, new Vector3(-62f, 0f, 32f), 90f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject propane = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/propane_tank/propane_tank_1k", "CityProps/PH/small_lpg_tank/small_lpg_tank_1k");
        if (propane != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_Propane_1", propane, 1.05f, new Vector3(58f, 0f, 33.5f), 20f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_Propane_2", propane, 1.05f, new Vector3(-59.5f, 0f, 33.5f), -35f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        // Yangi yuklangan fotogrammetriya PBR harbiy/angar jihozlari (aravacha, asboblar aravasi, temir darvoza, bochka pech, yashiklar):
        GameObject lpgTank = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/small_lpg_tank/small_lpg_tank_1k");
        if (lpgTank != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_LpgTank_W", lpgTank, 0.85f, new Vector3(-58.2f, 0f, 20.5f), 15f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_LpgTank_E", lpgTank, 0.85f, new Vector3(56.4f, 0f, 22.0f), -40f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject handTruck = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/hand_truck/hand_truck_1k");
        if (handTruck != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_HandTruck_W", handTruck, 1.45f, new Vector3(-48f, 0f, 24f), 65f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject toolCart = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/tool_cart/tool_cart_1k");
        if (toolCart != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_ToolCart_E", toolCart, 1.25f, new Vector3(48f, 0f, 26f), -125f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject woodCrate = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/wooden_crate_01/wooden_crate_01_1k");
        if (woodCrate != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_WoodCrate_NW", woodCrate, 1.35f, new Vector3(-34f, 0f, 52f), 22f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_WoodCrate_NE", woodCrate, 1.35f, new Vector3(34f, 0f, 52f), -18f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject cementBag = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/cement_bag/cement_bag_1k");
        if (cementBag != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_CementBag_W", cementBag, 0.95f, new Vector3(-32.2f, 0f, 51.4f), 45f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }
        GameObject barrelStove = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/barrel_stove/barrel_stove_1k");
        if (barrelStove != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_BarrelStove_SW", barrelStove, 1.35f, new Vector3(-44f, 0f, -44f), 30f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }
        GameObject ironGate = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/large_iron_gate/large_iron_gate_1k");
        if (ironGate != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_SecurityGate_W", ironGate, new Vector3(4.8f, 3.2f, 0.6f), new Vector3(-89.8f, 0f, -34f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject workbench = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/metal_office_desk/metal_office_desk_1k", "CityProps/Mint/wooden-workbench");
        if (workbench != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Hangar_Workbench", workbench, new Vector3(2.1f, 1.05f, 0.95f), new Vector3(-62f, 0f, 18.6f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject jerryCan = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/metal_jerrycan_green/metal_jerrycan_green_1k", "CityProps/Mint/red-fuel-jerry-can");
        if (jerryCan != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_FuelJerryCan", jerryCan, 0.56f, new Vector3(-60.5f, 0f, 30.2f), 28f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Hangar_FuelJerryCan_E", jerryCan, 0.56f, new Vector3(58.5f, 0f, 37.5f), -42f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }

        GameObject tank = RealisticPropHelper.LoadFirstAvailable("Vehicles/CityCars/vintage-world-war-tank");
        if (tank != null)
        {
            RealisticPropHelper.SpawnFittedVehicleByLength(
                eq, "Hangar_VintageTank", tank, 8.8f,
                new Vector3(54f, 0f, 28f), -142f,
                worldSpace: true, addBoxCollider: true, maxColliderHeight: 3.2f);
        }

        // Perimetr to'rli panjaralari va devor ustidagi radar antennalari (tashqi devorlarga aniq tekislangan X=+-92, Z=+-102!):
        GameObject fencePrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/modular_chainlink_fence/modular_chainlink_fence_1k");
        if (fencePrefab != null)
        {
            float[] fenceZs = { -42f, -18f, 18f, 42f };
            for (int f = 0; f < fenceZs.Length; f++)
            {
                RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_InnerFence_W_" + f, fencePrefab, new Vector3(4.4f, 2.5f, 0.35f), new Vector3(-90.4f, 0f, fenceZs[f]), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
                RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_InnerFence_E_" + f, fencePrefab, new Vector3(4.4f, 2.5f, 0.35f), new Vector3(90.4f, 0f, fenceZs[f]), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            }
            float[] roofFenceZs = { -54f, -20f, 20f, 54f };
            for (int f = 0; f < roofFenceZs.Length; f++)
            {
                RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_ParapetFence_W_" + f, fencePrefab, new Vector3(4.8f, 2.2f, 0.35f), new Vector3(-91.6f, 7.6f, roofFenceZs[f]), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
                RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_ParapetFence_E_" + f, fencePrefab, new Vector3(4.8f, 2.2f, 0.35f), new Vector3(91.6f, 7.6f, roofFenceZs[f]), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            }
        }

        GameObject dishPrefab = RealisticPropHelper.LoadFirstAvailable("Props/satelliteDishLarge");
        if (dishPrefab != null)
        {
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Arena_Dish_NW", dishPrefab, 2.6f, new Vector3(-44f, 7.6f, 101.6f), 155f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Arena_Dish_NE", dishPrefab, 2.6f, new Vector3(44f, 7.6f, 101.6f), -155f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Arena_Dish_SW", dishPrefab, 2.6f, new Vector3(-91.6f, 7.6f, -44f), 60f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
            RealisticPropHelper.SpawnFittedByMaxDim(eq, "Arena_Dish_SE", dishPrefab, 2.6f, new Vector3(91.6f, 7.6f, 44f), -60f, worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        }

        GameObject jerseyPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/concrete_road_barrier_02/concrete_road_barrier_02_1k", "CityProps/PH/concrete_road_barrier/concrete_road_barrier_1k", "CityProps/Mint/concrete-jersey-barrier");
        if (jerseyPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_ApcBarrier_1", jerseyPrefab, new Vector3(3.0f, 1.05f, 0.85f), new Vector3(-11.5f, 0f, 42.8f), 152f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_ApcBarrier_2", jerseyPrefab, new Vector3(3.0f, 1.05f, 0.85f), new Vector3(-15.0f, 0f, 41.6f), 152f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_ApcBarrier_3", jerseyPrefab, new Vector3(3.0f, 1.05f, 0.85f), new Vector3(-18.5f, 0f, 42.8f), 152f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_LaneBarrier_L", jerseyPrefab, new Vector3(3.0f, 1.05f, 0.85f), new Vector3(-4.5f, 0f, -24f), 12f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_LaneBarrier_R", jerseyPrefab, new Vector3(3.0f, 1.05f, 0.85f), new Vector3(4.5f, 0f, -24f), -12f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        GameObject milCrate = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/old_military_crate/old_military_crate_1k", "CityProps/PH/wooden_military_crate/wooden_military_crate_1k");
        if (milCrate != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_WallCrate_W", milCrate, new Vector3(1.8f, 1.15f, 1.3f), new Vector3(-88.5f, 0f, -28f), 90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
            RealisticPropHelper.SpawnFittedHorizontal(eq, "Arena_WallCrate_E", milCrate, new Vector3(1.8f, 1.15f, 1.3f), new Vector3(88.5f, 0f, 22f), -90f, worldSpace: true, groundBottom: true, uniformScale: true, alignLongestHorizontalToZ: false, addBoxCollider: true);
        }

        // Jangovar maydon bo'ylab strategik joylashtirilgan portlovchi qizil yoqilg'i bochkalari (1-2 o'qda zanjirli portlaydi!):
        Vector3[] arenaBarrels =
        {
            new Vector3(-7.8f, 0f, -31.5f),
            new Vector3( 7.8f, 0f, -31.5f),
            new Vector3(-13.8f, 0f, -5.2f),
            new Vector3(-12.6f, 0f, -4.4f),
            new Vector3( 13.8f, 0f, -5.2f),
            new Vector3(-24.5f, 0f, 18.0f),
            new Vector3( 24.5f, 0f, 18.0f),
            new Vector3(-18.0f, 0f, 44.5f),
            new Vector3( 18.0f, 0f, 44.5f),
            new Vector3( -5.5f, 0f, 77.5f),
            new Vector3(  5.5f, 0f, 77.5f),
            new Vector3(-34.0f, 0f, 33.0f),
            new Vector3( 34.0f, 0f, 33.0f)
        };
        for (int b = 0; b < arenaBarrels.Length; b++)
        {
            ExplosiveFuelBarrel.Spawn(eq, "Arena_ExplosiveBarrel_" + b, arenaBarrels[b], b * 37f);
        }
    }

    private static void BuildWallWithOptionalDoor(
        Transform roomTransform,
        string wallName,
        float span,
        float height,
        float thick,
        float doorWidth,
        float doorHeight,
        Vector3 wallBaseLocalPos,
        Quaternion outwardRot,
        bool hasDoor,
        float doorOffset,
        List<GameObject> staticBatch)
    {
        if (!hasDoor)
        {
            GameObject solid = new GameObject(wallName);
            solid.transform.SetParent(roomTransform, false);
            solid.transform.localPosition = wallBaseLocalPos;
            solid.transform.localRotation = outwardRot;
            staticBatch.Add(CreateBox("Panel", solid.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(span, height, thick), wallMat, true));
            return;
        }

        GameObject wallHolder = new GameObject(wallName + "_Doorway");
        wallHolder.transform.SetParent(roomTransform, false);
        wallHolder.transform.localPosition = wallBaseLocalPos;
        wallHolder.transform.localRotation = outwardRot;
        Transform wt = wallHolder.transform;

        float halfSpan = span * 0.5f;
        float leftEnd = doorOffset - doorWidth * 0.5f;
        float rightStart = doorOffset + doorWidth * 0.5f;

        float leftLen = leftEnd - (-halfSpan);
        if (leftLen > 0.05f)
        {
            float cx = (-halfSpan + leftEnd) * 0.5f;
            staticBatch.Add(CreateBox("LeftSeg", wt, new Vector3(cx, height * 0.5f, 0f), new Vector3(leftLen, height, thick), wallMat, true));
        }

        float rightLen = halfSpan - rightStart;
        if (rightLen > 0.05f)
        {
            float cx = (rightStart + halfSpan) * 0.5f;
            staticBatch.Add(CreateBox("RightSeg", wt, new Vector3(cx, height * 0.5f, 0f), new Vector3(rightLen, height, thick), wallMat, true));
        }

        float lintelH = Mathf.Max(0.2f, height - doorHeight);
        staticBatch.Add(CreateBox("Lintel", wt, new Vector3(doorOffset, doorHeight + lintelH * 0.5f, 0f), new Vector3(doorWidth, lintelH, thick), wallMat, true));
        staticBatch.Add(CreateBox("FrameL", wt, new Vector3(leftEnd + 0.04f, doorHeight * 0.5f, 0f), new Vector3(0.08f, doorHeight, thick + 0.06f), doorTrimMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("FrameR", wt, new Vector3(rightStart - 0.04f, doorHeight * 0.5f, 0f), new Vector3(0.08f, doorHeight, thick + 0.06f), doorTrimMat, false, Quaternion.identity, false));
        staticBatch.Add(CreateBox("FrameTop", wt, new Vector3(doorOffset, doorHeight - 0.04f, 0f), new Vector3(doorWidth, 0.08f, thick + 0.06f), doorTrimMat, false, Quaternion.identity, false));

        // Ikki yonga surilib ochiladigan taktik eshik (TacticalDoor):
        GameObject doorRoot = new GameObject(wallName + "_Door");
        doorRoot.transform.SetParent(wt, false);
        doorRoot.transform.localPosition = new Vector3(doorOffset, 0f, 0f);
        doorRoot.transform.localRotation = Quaternion.identity;

        float halfW = doorWidth * 0.5f;
        float leafWidth = halfW - 0.02f;
        GameObject leafPrefab = RealisticPropHelper.LoadFirstAvailable("CityProps/PH/rollershutter_door/rollershutter_door_1k", "MetroProps/sci-fi-sliding-door");

        GameObject leftPivot = BuildSlidingDoorLeaf(doorRoot.transform, "DoorLeaf_L", new Vector3(-halfW * 0.5f, 0f, 0f), leafWidth, leafWidth * 0.5f - 0.16f, leafPrefab, out Renderer ledLeft);
        GameObject rightPivot = BuildSlidingDoorLeaf(doorRoot.transform, "DoorLeaf_R", new Vector3(halfW * 0.5f, 0f, 0f), leafWidth, -leafWidth * 0.5f + 0.16f, leafPrefab, out Renderer ledRight);

        TacticalDoor door = doorRoot.AddComponent<TacticalDoor>();
        door.ConfigureSlidingDoor(leftPivot.transform, rightPivot.transform, halfW - 0.05f, ledLeft, ledRight);
    }

    private static GameObject BuildSlidingDoorLeaf(
        Transform doorRoot,
        string leafName,
        Vector3 pivotLocalPos,
        float leafWidth,
        float ledLocalX,
        GameObject leafPrefab,
        out Renderer ledRenderer)
    {
        GameObject pivot = new GameObject(leafName);
        pivot.transform.SetParent(doorRoot, false);
        pivot.transform.localPosition = pivotLocalPos;

        if (leafPrefab != null)
        {
            RealisticPropHelper.SpawnFittedHorizontal(
                pivot.transform, "DoorModel", leafPrefab,
                new Vector3(leafWidth, 2.48f, 0.14f),
                Vector3.zero, 0f,
                worldSpace: false, groundBottom: true, uniformScale: false,
                alignLongestHorizontalToZ: false, addBoxCollider: false);
            BoxCollider bc = pivot.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.25f, 0f);
            bc.size = new Vector3(leafWidth, 2.48f, 0.14f);
        }
        else
        {
            CreateDynamicBox("DoorSlab", pivot.transform, new Vector3(0f, 1.25f, 0f), new Vector3(leafWidth, 2.48f, 0.12f), doorMat, true);
            CreateDynamicBox("DoorRail", pivot.transform, new Vector3(0f, 1.08f, 0f), new Vector3(leafWidth + 0.01f, 0.07f, 0.15f), doorTrimMat, false);
        }

        string ledName = leafName.EndsWith("_L") ? "DoorStatusLED_L" : "DoorStatusLED_R";
        GameObject ledObj = CreateDynamicBox(ledName, pivot.transform, new Vector3(ledLocalX, 1.48f, 0f), new Vector3(0.20f, 0.07f, 0.16f), accentMat, false);
        ledRenderer = ledObj.GetComponent<Renderer>();
        return pivot;
    }

    private static GameObject CreateDynamicBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = scale;

        Renderer r = obj.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        if (!keepCollider)
        {
            Collider col = obj.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
        }
        return obj;
    }

    private static void EnsureSharedMaterials()
    {
        if (floorMat != null) return;

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        floorMat = TronEnvironmentBuilder.CreateArenaYardMaterial(new Vector2(18f, 18f));
        wallMat = TronEnvironmentBuilder.CreateWeatheredConcreteWallMaterial(new Vector2(18f, 1.5f), new Color(0.68f, 0.67f, 0.65f));
        crateMat = TronEnvironmentBuilder.CreateWeatheredConcreteWallMaterial(new Vector2(2f, 2f), new Color(0.46f, 0.46f, 0.45f));

        neonMat = CreateLitMaterial(litShader, new Color(0.24f, 0.26f, 0.28f), 0.68f, 0.38f, false, Color.black);
        accentMat = TronEnvironmentBuilder.CreateHazardConcreteMaterial(new Vector2(6f, 1f));
        whiteCyanMat = CreateLitMaterial(litShader, Color.white, 0.05f, 0.85f, true, new Color(2.4f, 2.45f, 2.55f));
        doorMat = CreateLitMaterial(litShader, new Color(0.28f, 0.30f, 0.32f), 0.62f, 0.34f, false, Color.black);
        doorTrimMat = CreateLitMaterial(litShader, new Color(0.36f, 0.38f, 0.40f), 0.65f, 0.40f, false, Color.black);
    }

    private static Material CreateTexturedLitMaterial(
        Shader shader,
        Color baseColor,
        float metallic,
        float smoothness,
        Texture2D albedoMap,
        Texture2D emissionMap,
        Color emissionColor,
        Vector2 tiling)
    {
        Material mat = CreateLitMaterial(shader, baseColor, metallic, smoothness, emissionMap != null, emissionColor);
        if (albedoMap != null)
        {
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", albedoMap);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", albedoMap);
                mat.SetTextureScale("_MainTex", tiling);
            }
        }
        if (emissionMap != null && mat.HasProperty("_EmissionMap"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", emissionMap);
            mat.SetTextureScale("_EmissionMap", tiling);
        }
        return mat;
    }

    private static Material CreateLitMaterial(Shader shader, Color baseColor, float metallic, float smoothness, bool emissive, Color emissionColor)
    {
        Material mat = new Material(shader);
        mat.enableInstancing = true;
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

    private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider)
    {
        return CreateBox(name, parent, pos, scale, mat, keepCollider, Quaternion.identity, true);
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider, Quaternion rotation, bool castShadows = true)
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
        if (r != null)
        {
            if (mat != null) r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
        }
        return obj;
    }
}
