using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Internetdan yuklangan 100% fotorealistik CC0 PBR 3D modellar
/// (CityReal 512px PBR .glb + CityProps/Mint .glb + Poly Haven yengil props + Vehicles/CityCars .glb)
/// asosida Ochiq Shaharning barcha tumanlari, bog'lari va xiyobonlarini 60 FPS streaming rejimida jonlantiruvchi tizim.
/// </summary>
public static class OpenCityRealDistrictsPopulator
{
    private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>(96);
    private static readonly Dictionary<Material, Material> NaturalTreeMatCache = new Dictionary<Material, Material>(16);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        PrefabCache.Clear();
        NaturalTreeMatCache.Clear();
    }

    public static void PopulateAllRealDistricts(
        Transform cityRoot,
        Action<GameObject, Vector2> registerDistrictChunk)
    {
        if (cityRoot == null) return;
        PrefabCache.Clear();
        NaturalTreeMatCache.Clear();

        GameObject landmarksRoot = new GameObject("City_RealLandmarks");
        landmarksRoot.transform.SetParent(cityRoot, false);
        Transform lm = landmarksRoot.transform;

        Material parkGrassMat = BuildParkGrassMaterial();

        // 1. MARKAZIY YASHIL BOG'LAR VA MAYDONLAR (4 ta fotorealistik shahar parki — PBR maysa, fontan, haykal, yengil PBR daraxtlar):
        BuildCentralParkBlock(cityRoot, lm, "Park_WestCenter", new Vector3(-122f, 0f, -40f), 46f, 46f, parkGrassMat, true, registerDistrictChunk);
        BuildCentralParkBlock(cityRoot, lm, "Park_EastCenter", new Vector3(122f, 0f, -40f), 46f, 46f, parkGrassMat, false, registerDistrictChunk);
        BuildCentralParkBlock(cityRoot, lm, "Park_NorthWest", new Vector3(-40f, 0f, 122f), 46f, 46f, parkGrassMat, false, registerDistrictChunk);
        BuildCentralParkBlock(cityRoot, lm, "Park_NorthEast", new Vector3(40f, 0f, 122f), 46f, 46f, parkGrassMat, true, registerDistrictChunk);

        // 2. DOIMIY KO'RINADIGAN 6 TA ASOSIY MARKAZIY RAMZIY BINO (~115k tris jami — barqaror 60 FPS uchun):
        SpawnBuilding(lm, "District_Hospital", "CityProps/Mint/hospital-building", new Vector3(-122f, 0f, -122f), new Vector3(36f, 22f, 32f), 0f, true);
        SpawnBuilding(lm, "District_PoliceHQ", "CityProps/Mint/police-station-building", new Vector3(114f, 0f, -114f), new Vector3(28f, 18f, 24f), 180f, true);
        SpawnBuilding(lm, "Downtown_Mall", "CityReal/Commercial/modern-shopping-mall", new Vector3(-42f, 0f, -124f), new Vector3(40f, 22f, 34f), 0f, true);
        SpawnBuilding(lm, "Downtown_Hotel", "CityReal/Commercial/hotel-building", new Vector3(40f, 0f, -122f), new Vector3(32f, 36f, 32f), 180f, true);
        SpawnBuilding(lm, "South_GlassTower", "CityReal/Towers/glass-skyscraper-tower", new Vector3(40f, 0f, -258f), new Vector3(32f, 50f, 30f), 180f, true);
        SpawnBuilding(lm, "North_GlassTower", "CityReal/Towers/glass-skyscraper-tower", new Vector3(-40f, 0f, 266f), new Vector3(28f, 56f, 28f), 0f, true);

        // Ichki halqa detallari va binolari (streamed):
        SpawnChunkProps(cityRoot, "Props_Hospital", new Vector2(-122f, -122f), registerDistrictChunk, p =>
        {
            SpawnVehicle(p, "Hosp_Amb1", "Vehicles/CityCars/box-ambulance-truck", 6.4f, new Vector3(-102f, 0f, -112f), 180f);
            SpawnVehicle(p, "Hosp_Amb2", "Vehicles/CityCars/box-ambulance-truck", 6.4f, new Vector3(-102f, 0f, -128f), 180f);
            SpawnProp(p, "Hosp_BusStop", "CityProps/Mint/metal-bus-stop-shelter", 4.6f, new Vector3(-92f, 0f, -118f), 90f, true);
            SpawnTree(p, "Hosp_Tree1", "CityReal/Trees/large-green-oak-tree", 8.2f, new Vector3(-142f, 0f, -104f), 25f);
            SpawnTree(p, "Hosp_Tree2", "CityReal/Trees/cypress-tree", 8.4f, new Vector3(-142f, 0f, -138f), 110f);
        });

        SpawnChunkProps(cityRoot, "Props_Police", new Vector2(122f, -122f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "District_FireStation", "CityReal/Civic/brick-fire-station", new Vector3(136f, 0f, -134f), new Vector3(22f, 15f, 20f), -90f, true);
            SpawnVehicle(p, "Pol_Car1", "Vehicles/CityCars/black-and-white-police-car", 4.9f, new Vector3(98f, 0f, -112f), 90f);
            SpawnVehicle(p, "Pol_Swat", "Vehicles/CityCars/swat-armored-truck", 7.2f, new Vector3(98f, 0f, -126f), 90f);
            SpawnVehicle(p, "Pol_FireTruck", "Vehicles/CityCars/red-fire-truck", 8.4f, new Vector3(136f, 0f, -112f), 0f);
            SpawnTree(p, "Pol_Tree1", "CityReal/Trees/tall-green-pine-tree", 8.2f, new Vector3(144f, 0f, -98f), 40f);
        });

        SpawnChunkProps(cityRoot, "Props_SouthDowntown", new Vector2(0f, -122f), registerDistrictChunk, p =>
        {
            SpawnProp(p, "DT_KioskW", "CityProps/Mint/street-newsstand-kiosk", 3.4f, new Vector3(-16f, 0f, -102f), 90f, true);
            SpawnProp(p, "DT_BusStopE", "CityProps/Mint/metal-bus-stop-shelter", 4.8f, new Vector3(16f, 0f, -104f), -90f, true);
            SpawnProp(p, "DT_BillboardW", "CityProps/Mint/blank-roadside-billboard", 7.2f, new Vector3(-64f, 0f, -96f), 45f, false);
            SpawnVehicle(p, "DT_TacticalSuv1", "Vehicles/CityCars/armored-black-suv", 5.0f, new Vector3(27.5f, 0f, -108f), -90f);
            SpawnVehicle(p, "DT_ArmyCargo1", "Vehicles/CityCars/army-cargo-truck", 8.8f, new Vector3(-26f, 0f, -146f), 90f);
            SpawnTree(p, "DT_Tree1", "CityReal/Trees/large-green-oak-tree", 7.8f, new Vector3(-18f, 0f, -142f), 15f);
            SpawnTree(p, "DT_Tree2", "CityReal/Trees/cypress-tree", 8.2f, new Vector3(18f, 0f, -142f), 95f);
        });

        SpawnChunkProps(cityRoot, "Civic_NorthWest", new Vector2(-122f, 134f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "Civic_Bank", "CityReal/Civic/neoclassical-bank-building", new Vector3(-136f, 0f, 134f), new Vector3(28f, 22f, 26f), 90f, true);
            SpawnBuilding(p, "Civic_GlassOffice", "CityReal/Towers/glass-office-building", new Vector3(-106f, 0f, 138f), new Vector3(24f, 34f, 22f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Civic_NorthEastExtra", new Vector2(116f, 118f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "Civic_CityHall", "CityReal/Civic/city-hall-building", new Vector3(124f, 0f, 132f), new Vector3(34f, 24f, 28f), 180f, true);
            SpawnBuilding(p, "Civic_Courthouse", "CityReal/Civic/courthouse-building", new Vector3(106f, 0f, 104f), new Vector3(24f, 18f, 22f), 0f, true);
        });

        // 3. O'RTA HALQA TUMANLARI (+-232m) — BARCHASI STREAMED CHUNKLARDA (GPU yukini minimal ushlash uchun):
        SpawnChunkProps(cityRoot, "Landmark_StadiumChunk", new Vector2(-232f, 232f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "Landmark_Stadium", "CityReal/Civic/soccer-stadium", new Vector3(-232f, 0f, 232f), new Vector3(84f, 26f, 74f), 0f, true);
        });

        SpawnChunkProps(cityRoot, "Landmark_UniversityChunk", new Vector2(-122f, 232f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "Landmark_University", "CityReal/Civic/modern-university-building", new Vector3(-122f, 0f, 212f), new Vector3(44f, 22f, 36f), 180f, true);
            SpawnBuilding(p, "Landmark_ArtDecoTower", "CityReal/Towers/art-deco-skyscraper", new Vector3(-122f, 0f, 258f), new Vector3(30f, 52f, 28f), 0f, true);
        });

        SpawnChunkProps(cityRoot, "Landmark_NorthTransitChunk", new Vector2(0f, 232f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "Landmark_TrainStation", "CityReal/Civic/brick-train-station", new Vector3(-40f, 0f, 220f), new Vector3(46f, 20f, 36f), 0f, true);
            SpawnBuilding(p, "Landmark_BusTerminal", "CityReal/Civic/bus-station", new Vector3(40f, 0f, 220f), new Vector3(46f, 18f, 36f), 180f, true);
            SpawnBuilding(p, "North_ModernSkyscraper", "CityReal/Towers/modern-office-skyscraper", new Vector3(40f, 0f, 266f), new Vector3(30f, 54f, 28f), 90f, true);

            // ChS2 elektr lokomotivi — vokzal peronidagi relslarda:
            SpawnVehicle(p, "Transit_Locomotive", "Vehicles/Chs2Train/source/Chs2Train", 19.5f, new Vector3(-40f, 0f, 244f), 90f);
        });

        SpawnChunkProps(cityRoot, "Landmark_NorthEastEntertainment", new Vector2(122f, 232f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "Landmark_Cinema", "CityReal/Commercial/movie-theater-building", new Vector3(122f, 0f, 216f), new Vector3(40f, 20f, 34f), 180f, true);
            SpawnBuilding(p, "Landmark_ParkingGarage", "CityReal/Commercial/concrete-parking-garage", new Vector3(122f, 0f, 262f), new Vector3(42f, 22f, 32f), 0f, true);
        });

        SpawnChunkProps(cityRoot, "Landmark_AirportChunk", new Vector2(232f, 232f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "Landmark_Airport", "CityReal/Civic/airport-terminal-building", new Vector3(232f, 0f, 240f), new Vector3(80f, 22f, 56f), -90f, true);
            SpawnBuilding(p, "Airport_Hangar1", "CityReal/Civic/aircraft-hangar", new Vector3(204f, 0f, 196f), new Vector3(30f, 15f, 24f), 0f, true);
            SpawnBuilding(p, "Airport_Hangar2", "CityReal/Civic/aircraft-hangar", new Vector3(256f, 0f, 196f), new Vector3(30f, 15f, 24f), 0f, true);
            SpawnBuilding(p, "Airport_ControlTower", "CityProps/Mint/airport-control-tower", new Vector3(274f, 0f, 236f), new Vector3(14f, 32f, 14f), -90f, true);
        });

        // 4. G'ARBIY BIZNES, AYOQSH, SUPERMARKET, QURILISH VA SHAHAR KVARTALLARI (x = -232, streamed):
        SpawnChunkProps(cityRoot, "West_CommercialHub", new Vector2(-232f, 122f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "West_GasStation", "CityReal/Commercial/modern-gas-station", new Vector3(-206f, 0f, 108f), new Vector3(32f, 11f, 26f), 90f, true);
            SpawnBuilding(p, "West_Supermarket", "CityReal/Commercial/supermarket-building", new Vector3(-254f, 0f, 108f), new Vector3(34f, 15f, 28f), 0f, true);
            SpawnBuilding(p, "West_Restaurant", "CityReal/Commercial/restaurant-building", new Vector3(-206f, 0f, 142f), new Vector3(26f, 14f, 22f), 180f, true);
            SpawnBuilding(p, "West_OfficeTower", "CityReal/Towers/modern-office-building", new Vector3(-256f, 0f, 142f), new Vector3(28f, 38f, 26f), 90f, true);
        });

        // (-232, +40): IntelServer (-180.5, 14.5) ni to'smasdan Qurilayotgan Osmono'par va O'rta Ofis
        SpawnChunkProps(cityRoot, "West_ConstructionZone", new Vector2(-232f, 44f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "West_SkyscraperConst", "CityReal/Towers/skyscraper-under-construction", new Vector3(-254f, 0f, 42f), new Vector3(36f, 44f, 34f), 90f, true);
            SpawnBuilding(p, "West_MidOffice", "CityReal/Towers/mid-rise-office-building", new Vector3(-214f, 0f, 52f), new Vector3(28f, 30f, 24f), 0f, true);
        });

        SpawnChunkProps(cityRoot, "West_UrbanBlock", new Vector2(-232f, -40f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "West_StorefrontRow", "CityReal/Residential/downtown-storefront-row", new Vector3(-208f, 0f, -26f), new Vector3(34f, 18f, 24f), 90f, true);
            SpawnBuilding(p, "West_NYCityBlock", "CityReal/Residential/new-york-city-block", new Vector3(-254f, 0f, -38f), new Vector3(40f, 28f, 36f), 0f, true);
            SpawnBuilding(p, "West_CornerBldg", "CityReal/Residential/city-block-corner-building", new Vector3(-208f, 0f, -58f), new Vector3(30f, 22f, 24f), 180f, true);
        });

        // Janubiy va Janubi-G'arbiy Turar-Joy Kvartallari (streamed):
        PopulateStreamedResidentialCluster(cityRoot, "Res_SW1", new Vector3(-232f, 0f, -122f), 86f, 50f, highRise: true, registerDistrictChunk);
        PopulateStreamedResidentialCluster(cityRoot, "Res_SW2", new Vector3(-232f, 0f, -232f), 86f, 86f, highRise: false, registerDistrictChunk);
        PopulateStreamedResidentialCluster(cityRoot, "Res_S1", new Vector3(-122f, 0f, -232f), 48f, 86f, highRise: true, registerDistrictChunk);

        SpawnChunkProps(cityRoot, "South_BoulevardDistrict", new Vector2(0f, -232f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "South_CommercialCenter", "CityReal/Commercial/modern-commercial-building", new Vector3(-40f, 0f, -214f), new Vector3(42f, 24f, 34f), 0f, true);
            SpawnBuilding(p, "South_BrutalistHQ", "CityReal/Towers/brutalist-concrete-building", new Vector3(-40f, 0f, -258f), new Vector3(38f, 32f, 30f), 180f, true);
            SpawnBuilding(p, "South_AptTower", "CityReal/Residential/apartment-tower-block", new Vector3(40f, 0f, -214f), new Vector3(34f, 42f, 32f), 0f, true);
        });

        PopulateStreamedResidentialCluster(cityRoot, "Res_S2", new Vector3(122f, 0f, -232f), 48f, 86f, highRise: true, registerDistrictChunk);
        PopulateStreamedResidentialCluster(cityRoot, "Res_SE2", new Vector3(232f, 0f, -232f), 86f, 86f, highRise: false, registerDistrictChunk);

        // 5. SHARQIY TURAR-JOY VA OG'IR SANOAT / NEFT ZAVODI ZONASI (x = +232, streamed):
        PopulateStreamedResidentialCluster(cityRoot, "Res_East1", new Vector3(232f, 0f, -122f), 86f, 50f, highRise: true, registerDistrictChunk);
        PopulateStreamedResidentialCluster(cityRoot, "Res_East2", new Vector3(232f, 0f, -40f), 86f, 50f, highRise: false, registerDistrictChunk);

        SpawnChunkProps(cityRoot, "East_FactoryZone", new Vector2(236f, 40f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "East_IndFactory", "CityReal/Industrial/industrial-factory-building", new Vector3(212f, 0f, 40f), new Vector3(42f, 22f, 38f), -90f, true);
            SpawnBuilding(p, "East_ModernFactory", "CityReal/Industrial/modern-factory-building", new Vector3(260f, 0f, 40f), new Vector3(38f, 20f, 36f), 90f, true);
        });

        SpawnChunkProps(cityRoot, "East_RefineryZone", new Vector2(236f, 122f), registerDistrictChunk, p =>
        {
            SpawnBuilding(p, "East_OilRefinery", "CityReal/Industrial/oil-refinery-plant", new Vector3(212f, 0f, 122f), new Vector3(44f, 28f, 42f), 0f, true);
            SpawnBuilding(p, "East_CementPlant", "CityReal/Industrial/cement-factory", new Vector3(260f, 0f, 114f), new Vector3(36f, 26f, 30f), 90f, true);
            SpawnBuilding(p, "East_MetalWarehouse", "CityProps/Mint/industrial-metal-warehouse", new Vector3(260f, 0f, 144f), new Vector3(34f, 14f, 22f), 180f, true);
        });

        // 6. TASHQI RING BLOKLARI (+-360m — STREAMED SEKTORLARDA, 60 FPS UCHUN):
        PopulateStreamedOuterPerimeter(cityRoot, registerDistrictChunk);

        // 6.5. ICHKI VA O'RTA SHAHAR KVARTALLARINI QO'SHIMCHA HAQIQIY BINOLAR BILAN ZICH TO'LDIRISH (Streamed):
        PopulateExtraInnerCityBlocks(cityRoot, registerDistrictChunk);

        // 7. BOSH KO'CHALAR BO'YLAB YENGIL FOTOREALISTIK DARAXT XIYOBONLARI (Streamed):
        PopulateAvenueTreeBoulevards(cityRoot, registerDistrictChunk);

        // 8. SHOH KO'CHALARDA MAHALLIY HAYOT: gidrantlar, chiqindi qutilari, fonarlar,
        // elektr shkaflari, o't-butalar va yopiq mashinalar (PH ishlatilmagan PBR paketlar, streamed):
        PopulateStreetLifeProps(cityRoot, registerDistrictChunk);
    }

    private static void PopulateStreetLifeProps(Transform cityRoot, Action<GameObject, Vector2> registerChunk)
    {
        string lamp = "CityProps/PH/street_lamp_02/street_lamp_02_1k";
        string hydrant = "CityProps/PH/fire_hydrant/fire_hydrant_1k";
        string trashCan = "CityProps/PH/metal_trash_can/metal_trash_can_1k";
        string trashBag = "CityProps/PH/trashbag/trashbag_1k";
        string utilBox = "CityProps/PH/utility_box_02/utility_box_02_1k";
        string coveredCar = "CityProps/PH/covered_car/covered_car_1k";
        string hvac = "CityProps/Real/hvac";
        string aircon = "CityProps/PH/exterior_aircon_unit/exterior_aircon_unit_1k";
        string[] shrubs =
        {
            "CityProps/PH/shrub_01/shrub_01_1k",
            "CityProps/PH/shrub_02/shrub_02_1k",
            "CityProps/PH/shrub_03/shrub_03_1k"
        };

        // A) Markaziy Shimol-Janub shoh ko'chasi (x=0) ikki cheti — chorrahalar bo'sh qoladi:
        for (int seg = 0; seg < 2; seg++)
        {
            float zStart = seg == 0 ? -400f : 62f;
            float zEnd = seg == 0 ? -62f : 400f;
            SpawnChunkProps(cityRoot, $"StreetLife_NS_{seg}", new Vector2(0f, (zStart + zEnd) * 0.5f), registerChunk, p =>
            {
                int n = 0;
                for (float z = zStart; z <= zEnd; z += 30f)
                {
                    if (Mathf.Abs(Mathf.Abs(z) - 80f) < 15f || Mathf.Abs(Mathf.Abs(z) - 165f) < 15f || Mathf.Abs(Mathf.Abs(z) - 300f) < 15f) continue;
                    switch (n % 6)
                    {
                        case 0: SpawnProp(p, $"SL_Lamp_{n}", lamp, 4.6f, new Vector3(-11.5f, 0f, z), 90f, false); break;
                        case 1: SpawnProp(p, $"SL_Hyd_{n}", hydrant, 0.72f, new Vector3(11.2f, 0f, z), 0f, false); break;
                        case 2: SpawnProp(p, $"SL_Can_{n}", trashCan, 0.85f, new Vector3(-11.3f, 0f, z), 25f, false); break;
                        case 3: SpawnProp(p, $"SL_Util_{n}", utilBox, 1.6f, new Vector3(12.2f, 0f, z), -90f, true); break;
                        case 4: SpawnProp(p, $"SL_Bag_{n}", trashBag, 0.8f, new Vector3(-10.9f, 0f, z), 140f, false); break;
                        default: SpawnProp(p, $"SL_Shrub_{n}", shrubs[n % shrubs.Length], 1.25f, new Vector3(11.6f, 0f, z), (n * 57f) % 360f, false); break;
                    }
                    n++;
                }

                // Bordyur chetida turgan yopiq (qoplamali) mashinalar:
                float[] carZ = { -286f, -148f, 96f, 188f, 332f };
                for (int c = 0; c < carZ.Length; c++)
                {
                    if (carZ[c] < zStart || carZ[c] > zEnd) continue;
                    float side = (c % 2 == 0) ? 1f : -1f;
                    SpawnProp(p, $"SL_CoverCar_{c}", coveredCar, 4.6f, new Vector3(side * 8.6f, 0f, carZ[c]), side > 0f ? 0f : 180f, true);
                }
            });
        }

        // B) Sharq-G'arb chorrazi ko'chalar (z = +-80, x = -260..+260):
        for (int side = -1; side <= 1; side += 2)
        {
            float zLine = side * 80f;
            int sideIdx = side;
            SpawnChunkProps(cityRoot, $"StreetLife_EW_{sideIdx}", new Vector2(0f, zLine), registerChunk, p =>
            {
                int n = 0;
                for (float x = -258f; x <= 258f; x += 30f)
                {
                    if (Mathf.Abs(x) < 18f || Mathf.Abs(Mathf.Abs(x) - 165f) < 15f) continue;
                    float zProp = zLine + (sideIdx > 0 ? -12f : 12f);
                    switch (n % 5)
                    {
                        case 0: SpawnProp(p, $"EW_Lamp_{n}", lamp, 4.6f, new Vector3(x, 0f, zProp), 0f, false); break;
                        case 1: SpawnProp(p, $"EW_Can_{n}", trashCan, 0.85f, new Vector3(x + 2f, 0f, zProp), -35f, false); break;
                        case 2: SpawnProp(p, $"EW_Hyd_{n}", hydrant, 0.72f, new Vector3(x, 0f, zProp), 90f, false); break;
                        case 3: SpawnProp(p, $"EW_Shrub_{n}", shrubs[n % shrubs.Length], 1.25f, new Vector3(x - 2f, 0f, zProp), (n * 41f) % 360f, false); break;
                        default: SpawnProp(p, $"EW_Bag_{n}", trashBag, 0.8f, new Vector3(x + 1f, 0f, zProp), 75f, false); break;
                    }
                    n++;
                }
            });
        }

        // C) Sanoat zonasi binolari yonida HVAC va konditsioner bloklari (yer sathida):
        SpawnChunkProps(cityRoot, "StreetLife_IndustrialUnits", new Vector2(236f, 80f), registerChunk, p =>
        {
            SpawnProp(p, "Ind_Hvac1", hvac, 2.2f, new Vector3(206f, 0f, 26f), 90f, true);
            SpawnProp(p, "Ind_Hvac2", hvac, 2.4f, new Vector3(266f, 0f, 30f), -90f, true);
            SpawnProp(p, "Ind_Aircon1", aircon, 1.2f, new Vector3(206f, 0f, 58f), 0f, false);
            SpawnProp(p, "Ind_Aircon2", aircon, 1.2f, new Vector3(266f, 0f, 108f), 180f, false);
            SpawnProp(p, "Ind_Hvac3", hvac, 2.0f, new Vector3(206f, 0f, 138f), 45f, true);
        });
    }

    private static void BuildCentralParkBlock(
        Transform cityRoot,
        Transform landmarksParent,
        string parkName,
        Vector3 center,
        float w,
        float d,
        Material grassMat,
        bool hasFountain,
        Action<GameObject, Vector2> registerChunk)
    {
        // Real Poly Haven PBR o't maysazori:
        GameObject lawn = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lawn.name = parkName + "_Lawn";
        lawn.isStatic = true;
        lawn.transform.SetParent(landmarksParent, false);
        lawn.transform.position = new Vector3(center.x, 0.02f, center.z);
        lawn.transform.localScale = new Vector3(w, 0.04f, d);
        Collider lawnCol = lawn.GetComponent<Collider>();
        if (lawnCol != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(lawnCol);
            else UnityEngine.Object.DestroyImmediate(lawnCol);
        }
        Renderer lr = lawn.GetComponent<Renderer>();
        if (lr != null)
        {
            if (grassMat != null) lr.sharedMaterial = grassMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Fotorealistik park detallari (tosh fontan / bronza haykal, 5 ta yengil PBR daraxt, skameykalar, fonarlar — streamed):
        SpawnChunkProps(cityRoot, parkName + "_Details", new Vector2(center.x, center.z), registerChunk, p =>
        {
            if (hasFountain)
            {
                SpawnProp(p, parkName + "_Fountain", "CityProps/Mint/stone-garden-fountain", 5.2f, center + new Vector3(0f, 0.04f, 0f), 0f, true);
            }
            else
            {
                SpawnProp(p, parkName + "_Statue", "CityProps/PH/horse_statue_01/horse_statue_01_1k", 3.8f, center + new Vector3(0f, 0.04f, 0f), 45f, true);
            }

            Vector3[] treeOffsets =
            {
                new Vector3(-17f, 0f, -17f),
                new Vector3( 17f, 0f, -17f),
                new Vector3(-17f, 0f,  17f),
                new Vector3( 17f, 0f,  17f),
                new Vector3(  0f, 0f,  18f)
            };
            string[] treePaths =
            {
                "CityReal/Trees/large-green-oak-tree",
                "CityReal/Trees/tall-green-pine-tree",
                "CityReal/Trees/cypress-tree"
            };
            for (int i = 0; i < treeOffsets.Length; i++)
            {
                SpawnTree(p, $"{parkName}_Tree_{i}", treePaths[i % treePaths.Length], 7.8f + (i % 3) * 1.2f, center + treeOffsets[i], i * 67f);
            }

            SpawnProp(p, parkName + "_Bench1", "CityProps/PH/painted_wooden_bench/painted_wooden_bench_1k", 2.1f, center + new Vector3(-7.5f, 0.04f, -7.5f), 45f, false);
            SpawnProp(p, parkName + "_Bench2", "CityProps/PH/painted_wooden_bench/painted_wooden_bench_1k", 2.1f, center + new Vector3(7.5f, 0.04f, 7.5f), -135f, false);
            SpawnProp(p, parkName + "_Planter1", "CityProps/PH/planter_box_01/planter_box_01_1k", 1.9f, center + new Vector3(-12f, 0.04f, 12f), 0f, false);
            SpawnProp(p, parkName + "_Lamp1", "CityProps/Mint/double-arm-street-lamp", 5.8f, center + new Vector3(-20.5f, 0.04f, -20.5f), 45f, false);
            SpawnProp(p, parkName + "_Lamp2", "CityProps/Mint/double-arm-street-lamp", 5.8f, center + new Vector3(20.5f, 0.04f, 20.5f), -135f, false);
        });
    }

    private static void PopulateStreamedResidentialCluster(
        Transform cityRoot,
        string tag,
        Vector3 center,
        float spanX,
        float spanZ,
        bool highRise,
        Action<GameObject, Vector2> registerChunk)
    {
        string[] highPool =
        {
            "CityReal/Residential/apartment-tower-block",
            "CityReal/Residential/hong-kong-apartment-tower",
            "CityReal/Residential/soviet-panel-apartment-block",
            "CityReal/Residential/modern-apartment-building",
            "CityReal/Residential/brick-apartment-building",
            "CityReal/Towers/mid-rise-office-building",
            "CityReal/Towers/modern-office-building",
            "CityReal/Commercial/hotel-building"
        };
        string[] urbanBlockPool =
        {
            "CityReal/Residential/soviet-panel-apartment-block",
            "CityReal/Residential/brick-apartment-building",
            "CityReal/Residential/new-york-city-block",
            "CityReal/Residential/city-block-corner-building",
            "CityReal/Residential/downtown-storefront-row",
            "CityReal/Residential/modern-apartment-building",
            "CityReal/Commercial/modern-commercial-building",
            "CityReal/Commercial/supermarket-building"
        };

        string[] pool = highRise ? highPool : urbanBlockPool;
        int cols = spanX > 65f ? 2 : 1;
        int rows = spanZ > 65f ? 2 : 1;
        float stepX = cols > 1 ? spanX * 0.48f : 0f;
        float stepZ = rows > 1 ? spanZ * 0.48f : 0f;
        float bFootX = cols > 1 ? 35f : 38f;
        float bFootZ = rows > 1 ? 35f : 38f;
        int seed = Mathf.Abs(tag.GetHashCode());

        SpawnChunkProps(cityRoot, tag, new Vector2(center.x, center.z), registerChunk, p =>
        {
            int idx = 0;
            for (int gx = 0; gx < cols; gx++)
            {
                for (int gz = 0; gz < rows; gz++)
                {
                    float ox = cols > 1 ? (gx == 0 ? -stepX * 0.5f : stepX * 0.5f) : 0f;
                    float oz = rows > 1 ? (gz == 0 ? -stepZ * 0.5f : stepZ * 0.5f) : 0f;
                    int pick = (seed + idx * 3) % pool.Length;
                    float height = highRise ? (28f + ((seed + idx) % 4) * 7f) : (18f + ((seed + idx) % 3) * 5f);
                    float yaw = ((seed + idx) % 4) * 90f;
                    SpawnBuilding(p, $"{tag}_B{idx}", pool[pick], center + new Vector3(ox, 0f, oz), new Vector3(bFootX, height, bFootZ), yaw, true);
                    idx++;
                }
            }
        });
    }

    private static void PopulateStreamedOuterPerimeter(
        Transform cityRoot,
        Action<GameObject, Vector2> registerChunk)
    {
        // 14 ta tashqi sektor chunki (har birida 2 ta haqiqiy PBR bino — yaqinlashganda avtomatik yuklanadi):
        string[] outerPool =
        {
            "CityReal/Towers/glass-skyscraper-tower",
            "CityReal/Towers/modern-office-skyscraper",
            "CityReal/Towers/art-deco-skyscraper",
            "CityReal/Towers/brutalist-concrete-building",
            "CityReal/Residential/soviet-panel-apartment-block",
            "CityReal/Residential/hong-kong-apartment-tower",
            "CityReal/Residential/apartment-tower-block",
            "CityReal/Residential/new-york-city-block",
            "CityReal/Commercial/modern-shopping-mall",
            "CityReal/Commercial/concrete-parking-garage",
            "CityReal/Industrial/industrial-factory-building",
            "CityReal/Industrial/abandoned-warehouse-building",
            "CityReal/Industrial/oil-refinery-plant",
            "CityReal/Industrial/cement-factory",
            "CityReal/Towers/glass-office-building",
            "CityReal/Residential/brick-apartment-building"
        };

        Vector2[,] sectorPairs =
        {
            // Shimoliy chekka (z = +360):
            { new Vector2(-360f,  360f), new Vector2(-232f,  360f) },
            { new Vector2(-122f,  360f), new Vector2( -40f,  360f) },
            { new Vector2(  40f,  360f), new Vector2( 122f,  360f) },
            { new Vector2( 232f,  360f), new Vector2( 360f,  360f) },
            // Janubiy chekka (z = -360):
            { new Vector2(-360f, -360f), new Vector2(-232f, -360f) },
            { new Vector2(-122f, -360f), new Vector2( -40f, -360f) },
            { new Vector2(  40f, -360f), new Vector2( 122f, -360f) },
            { new Vector2( 232f, -360f), new Vector2( 360f, -360f) },
            // G'arbiy chekka (x = -360):
            { new Vector2(-360f, -232f), new Vector2(-360f, -122f) },
            { new Vector2(-360f,  -40f), new Vector2(-360f,   40f) },
            { new Vector2(-360f,  122f), new Vector2(-360f,  232f) },
            // Sharqiy chekka (x = +360):
            { new Vector2( 360f, -232f), new Vector2( 360f, -122f) },
            { new Vector2( 360f,  -40f), new Vector2( 360f,   40f) },
            { new Vector2( 360f,  122f), new Vector2( 360f,  232f) },
            // KENGAYTIRILGAN ULKAN TASHQI MEGAPOLIS HALQASI (+-535m — 18 ta qo'shimcha real 3D tuman!):
            // Shimoliy megapolis (z = +535):
            { new Vector2(-535f,  535f), new Vector2(-380f,  535f) },
            { new Vector2(-220f,  535f), new Vector2( -80f,  535f) },
            { new Vector2(  80f,  535f), new Vector2( 220f,  535f) },
            { new Vector2( 380f,  535f), new Vector2( 535f,  535f) },
            // Janubiy megapolis (z = -535):
            { new Vector2(-535f, -535f), new Vector2(-380f, -535f) },
            { new Vector2(-220f, -535f), new Vector2( -80f, -535f) },
            { new Vector2(  80f, -535f), new Vector2( 220f, -535f) },
            { new Vector2( 380f, -535f), new Vector2( 535f, -535f) },
            // G'arbiy megapolis (x = -535):
            { new Vector2(-535f, -380f), new Vector2(-535f, -220f) },
            { new Vector2(-535f,  -80f), new Vector2(-535f,   80f) },
            { new Vector2(-535f,  220f), new Vector2(-535f,  380f) },
            // Sharqiy megapolis (x = +535):
            { new Vector2( 535f, -380f), new Vector2( 535f, -220f) },
            { new Vector2( 535f,  -80f), new Vector2( 535f,   80f) },
            { new Vector2( 535f,  220f), new Vector2( 535f,  380f) },
            // SUPER-MEGAPOLIS TASHQI HALQASI (+-725m — yana 16 ta ulkan real 3D tuman, 60 FPS streamed!):
            { new Vector2(-725f,  725f), new Vector2(-500f,  725f) },
            { new Vector2(-260f,  725f), new Vector2( -90f,  725f) },
            { new Vector2(  90f,  725f), new Vector2( 260f,  725f) },
            { new Vector2( 500f,  725f), new Vector2( 725f,  725f) },
            { new Vector2(-725f, -725f), new Vector2(-500f, -725f) },
            { new Vector2(-260f, -725f), new Vector2( -90f, -725f) },
            { new Vector2(  90f, -725f), new Vector2( 260f, -725f) },
            { new Vector2( 500f, -725f), new Vector2( 725f, -725f) },
            { new Vector2(-725f, -500f), new Vector2(-725f, -260f) },
            { new Vector2(-725f,  -90f), new Vector2(-725f,   90f) },
            { new Vector2(-725f,  260f), new Vector2(-725f,  500f) },
            { new Vector2( 725f, -500f), new Vector2( 725f, -260f) },
            { new Vector2( 725f,  -90f), new Vector2( 725f,   90f) },
            { new Vector2( 725f,  260f), new Vector2( 725f,  500f) }
        };

        int sectorCount = sectorPairs.GetLength(0);
        for (int s = 0; s < sectorCount; s++)
        {
            Vector2 a = sectorPairs[s, 0];
            Vector2 b = sectorPairs[s, 1];
            Vector2 mid = (a + b) * 0.5f;
            int idxA = (s * 2) % outerPool.Length;
            int idxB = (s * 2 + 1) % outerPool.Length;
            int sec = s;
            bool isMegaOuter = sec >= 14;

            SpawnChunkProps(cityRoot, $"OuterSector_{sec}", mid, registerChunk, p =>
            {
                float hA = (isMegaOuter ? 40f : 28f) + (sec % 4) * 10f;
                float hB = (isMegaOuter ? 38f : 26f) + ((sec + 2) % 4) * 11f;
                float foot = isMegaOuter ? 68f : 54f;
                SpawnBuilding(p, $"OuterBldg_{sec}_A", outerPool[idxA], new Vector3(a.x, 0f, a.y), new Vector3(foot, hA, foot), (sec * 90f) % 360f, true);
                SpawnBuilding(p, $"OuterBldg_{sec}_B", outerPool[idxB], new Vector3(b.x, 0f, b.y), new Vector3(foot, hB, foot), ((sec + 1) * 90f) % 360f, true);
            });
        }

        // YANGI 3 TA ULKAN RAMZIY MEGAPOLIS OB'YEKTI (Harbiy Aviabaza + Katta Stadion + Qizil Osma Ko'prik):
        SpawnChunkProps(cityRoot, "Landmark_MilitaryAirbase", new Vector2(380f, 232f), registerChunk, p =>
        {
            SpawnBuilding(p, "Airbase_HangarA", "CityReal/Civic/aircraft-hangar", new Vector3(382f, 0f, 268f), new Vector3(38f, 18f, 30f), 180f, true);
            SpawnBuilding(p, "Airbase_ControlTower", "CityProps/Mint/airport-control-tower", new Vector3(418f, 0f, 250f), new Vector3(16f, 36f, 16f), -90f, true);
            SpawnProp(p, "Airbase_StealthJet1", "CityProps/Mint/stealth-fighter-jet", 18.5f, new Vector3(358f, 0f, 214f), 25f, true);
            SpawnProp(p, "Airbase_StealthJet2", "CityProps/Mint/stealth-fighter-jet", 18.5f, new Vector3(388f, 0f, 214f), 25f, true);
            SpawnProp(p, "Airbase_AttackHeli", "CityProps/Mint/attack-helicopter", 16.5f, new Vector3(356f, 0f, 246f), -35f, true);
            SpawnProp(p, "Airbase_TransHeli", "CityProps/Mint/military-transport-helicopter", 19.5f, new Vector3(404f, 0f, 226f), -120f, true);
            SpawnProp(p, "Airbase_IronGate", "CityProps/PH/large_iron_gate/large_iron_gate_1k", 4.6f, new Vector3(346f, 0f, 232f), 90f, true);
            SpawnProp(p, "Airbase_WoodenCrate", "CityProps/PH/wooden_crate_01/wooden_crate_01_1k", 1.35f, new Vector3(372f, 0f, 250f), 15f, true);
            SpawnProp(p, "Airbase_CementBags", "CityProps/PH/cement_bag/cement_bag_1k", 1.15f, new Vector3(374.2f, 0f, 251.5f), -30f, false);
        });

        SpawnChunkProps(cityRoot, "Landmark_ProFootballStadium", new Vector2(-380f, -120f), registerChunk, p =>
        {
            SpawnBuilding(p, "Mega_FootballStadium", "CityReal/Civic/football-stadium", new Vector3(-380f, 0f, -120f), new Vector3(92f, 30f, 78f), 90f, true);
        });

        SpawnChunkProps(cityRoot, "Landmark_RedSuspensionBridge", new Vector2(0f, 392f), registerChunk, p =>
        {
            SpawnBuilding(p, "Grand_RedBridge", "CityReal/Civic/red-suspension-bridge", new Vector3(0f, 0f, 392f), new Vector3(138f, 40f, 26f), 0f, false);
        });

        // Og'ir 67.4 MB TriCorner o'rniga yengil 0.89 MB brutalist bino (RAM va qotishni keskin kamaytiradi):
        SpawnChunkProps(cityRoot, "Landmark_TriCorner", new Vector2(-360f, 40f), registerChunk, p =>
        {
            SpawnBuilding(p, "Landmark_TriCornerBldg", "CityReal/Towers/brutalist-concrete-building", new Vector3(-360f, 0f, 40f), new Vector3(44f, 42f, 42f), 90f, true);
            SpawnProp(p, "TriCorner_BarrelStove", "CityProps/PH/barrel_stove/barrel_stove_1k", 1.35f, new Vector3(-335f, 0f, 42f), 20f, true);
            SpawnProp(p, "TriCorner_WheelRim", "CityProps/PH/rusted_wheel_rim_01/rusted_wheel_rim_01_1k", 0.72f, new Vector3(-333f, 0f, 44f), 45f, false);
        });
    }

    private static void PopulateExtraInnerCityBlocks(
        Transform cityRoot,
        Action<GameObject, Vector2> registerChunk)
    {
        // Shahar ichki va o'rta ko'chalari bo'ylab qo'shimcha 24 ta zich kvartal binolari (streamed, GPU instanced + LOD):
        SpawnChunkProps(cityRoot, "Extra_DowntownWestWing", new Vector2(-122f, 40f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_WestOffice1", "CityReal/Towers/mid-rise-office-building", new Vector3(-122f, 0f, 34f), new Vector3(30f, 32f, 26f), 0f, true);
            SpawnBuilding(p, "Extra_WestStore1", "CityReal/Commercial/modern-commercial-building", new Vector3(-148f, 0f, 52f), new Vector3(28f, 20f, 24f), 90f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_DowntownEastWing", new Vector2(122f, 40f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_EastGlassTower", "CityReal/Towers/glass-office-building", new Vector3(144f, 0f, 16f), new Vector3(28f, 38f, 26f), -90f, true);
            SpawnBuilding(p, "Extra_EastAptBlock", "CityReal/Residential/modern-apartment-building", new Vector3(146f, 0f, -14f), new Vector3(30f, 26f, 26f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_SouthPlazaCorners", new Vector2(0f, -165f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_SouthCafeW", "CityReal/Commercial/restaurant-building", new Vector3(-56f, 0f, -146f), new Vector3(26f, 15f, 22f), 90f, true);
            SpawnBuilding(p, "Extra_SouthStoreE", "CityReal/Residential/downtown-storefront-row", new Vector3(56f, 0f, -146f), new Vector3(32f, 19f, 22f), -90f, true);
            SpawnBuilding(p, "Extra_SouthAptW", "CityReal/Residential/brick-apartment-building", new Vector3(-36f, 0f, -172f), new Vector3(30f, 26f, 26f), 0f, true);
            SpawnBuilding(p, "Extra_SouthAptE", "CityReal/Residential/soviet-panel-apartment-block", new Vector3(36f, 0f, -172f), new Vector3(32f, 28f, 26f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_NorthAvenueFlanks", new Vector2(0f, 165f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_NorthTowerW", "CityReal/Towers/modern-office-building", new Vector3(-58f, 0f, 168f), new Vector3(30f, 42f, 28f), 90f, true);
            SpawnBuilding(p, "Extra_NorthTowerE", "CityReal/Towers/art-deco-skyscraper", new Vector3(58f, 0f, 168f), new Vector3(30f, 46f, 28f), -90f, true);
            SpawnBuilding(p, "Extra_NorthCinemaW", "CityReal/Commercial/supermarket-building", new Vector3(-136f, 0f, 178f), new Vector3(32f, 16f, 26f), 0f, true);
            SpawnBuilding(p, "Extra_NorthGarageE", "CityReal/Commercial/concrete-parking-garage", new Vector3(136f, 0f, 178f), new Vector3(36f, 20f, 28f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_MidRingWest", new Vector2(-296f, 0f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_MW_NYBlock", "CityReal/Residential/new-york-city-block", new Vector3(-296f, 0f, -38f), new Vector3(38f, 28f, 34f), 90f, true);
            SpawnBuilding(p, "Extra_MW_HKTower", "CityReal/Residential/hong-kong-apartment-tower", new Vector3(-296f, 0f, 38f), new Vector3(32f, 44f, 30f), -90f, true);
            SpawnBuilding(p, "Extra_MW_Office", "CityReal/Towers/modern-office-skyscraper", new Vector3(-298f, 0f, 122f), new Vector3(32f, 48f, 30f), 0f, true);
            SpawnBuilding(p, "Extra_MW_Mall", "CityReal/Commercial/modern-shopping-mall", new Vector3(-298f, 0f, -122f), new Vector3(40f, 22f, 32f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_MidRingEast", new Vector2(296f, 0f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_ME_Warehouse", "CityReal/Industrial/abandoned-warehouse-building", new Vector3(300f, 0f, -42f), new Vector3(42f, 18f, 34f), 90f, true);
            SpawnBuilding(p, "Extra_ME_Factory", "CityReal/Industrial/modern-factory-building", new Vector3(300f, 0f, 42f), new Vector3(40f, 22f, 34f), -90f, true);
            SpawnBuilding(p, "Extra_ME_Hotel", "CityReal/Commercial/hotel-building", new Vector3(298f, 0f, -124f), new Vector3(34f, 38f, 32f), 0f, true);
            SpawnBuilding(p, "Extra_ME_AptTower", "CityReal/Residential/apartment-tower-block", new Vector3(298f, 0f, 124f), new Vector3(34f, 40f, 32f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_OuterCornersFill", new Vector2(-122f, -310f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_SW_Brutalist", "CityReal/Towers/brutalist-concrete-building", new Vector3(-124f, 0f, -304f), new Vector3(38f, 36f, 32f), 0f, true);
            SpawnBuilding(p, "Extra_SW_Corner", "CityReal/Residential/city-block-corner-building", new Vector3(-188f, 0f, -304f), new Vector3(34f, 24f, 30f), 90f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_OuterSouthEastFill", new Vector2(122f, -310f), registerChunk, p =>
        {
            SpawnBuilding(p, "Extra_SE_Glass", "CityReal/Towers/glass-skyscraper-tower", new Vector3(124f, 0f, -304f), new Vector3(34f, 52f, 32f), 180f, true);
            SpawnBuilding(p, "Extra_SE_Apt", "CityReal/Residential/hong-kong-apartment-tower", new Vector3(188f, 0f, -304f), new Vector3(34f, 44f, 32f), -90f, true);
        });

        // Tashqi halqadagi (300..460m) bo'sh ochiq maydonlarni zich kvartal binolari bilan yopish (yo'llarga tegmasdan):
        SpawnChunkProps(cityRoot, "Extra_OuterNorthBand", new Vector2(0f, 380f), registerChunk, p =>
        {
            SpawnBuilding(p, "OuterN_AptW", "CityReal/Residential/modern-apartment-building", new Vector3(-228f, 0f, 380f), new Vector3(38f, 30f, 32f), 0f, true);
            SpawnBuilding(p, "OuterN_TowerW", "CityReal/Towers/modern-office-building", new Vector3(-122f, 0f, 380f), new Vector3(36f, 44f, 32f), 90f, true);
            SpawnBuilding(p, "OuterN_TowerE", "CityReal/Towers/glass-office-building", new Vector3(122f, 0f, 380f), new Vector3(36f, 46f, 32f), -90f, true);
            SpawnBuilding(p, "OuterN_AptE", "CityReal/Residential/apartment-tower-block", new Vector3(228f, 0f, 380f), new Vector3(38f, 38f, 32f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_OuterSouthBand", new Vector2(0f, -380f), registerChunk, p =>
        {
            SpawnBuilding(p, "OuterS_BlockW", "CityReal/Residential/new-york-city-block", new Vector3(-228f, 0f, -380f), new Vector3(40f, 30f, 34f), 0f, true);
            SpawnBuilding(p, "OuterS_HotelW", "CityReal/Commercial/hotel-building", new Vector3(-122f, 0f, -380f), new Vector3(36f, 40f, 32f), 90f, true);
            SpawnBuilding(p, "OuterS_MallC", "CityReal/Commercial/modern-shopping-mall", new Vector3(-40f, 0f, -380f), new Vector3(40f, 22f, 34f), 0f, true);
            SpawnBuilding(p, "OuterS_TowerC", "CityReal/Towers/art-deco-skyscraper", new Vector3(40f, 0f, -380f), new Vector3(34f, 50f, 32f), 180f, true);
            SpawnBuilding(p, "OuterS_OfficeE", "CityReal/Towers/mid-rise-office-building", new Vector3(122f, 0f, -380f), new Vector3(36f, 36f, 32f), -90f, true);
            SpawnBuilding(p, "OuterS_AptE", "CityReal/Residential/soviet-panel-apartment-block", new Vector3(228f, 0f, -380f), new Vector3(40f, 32f, 32f), 180f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_OuterEastBand", new Vector2(380f, -80f), registerChunk, p =>
        {
            SpawnBuilding(p, "OuterE_Ind1", "CityReal/Industrial/modern-factory-building", new Vector3(380f, 0f, 122f), new Vector3(40f, 22f, 34f), -90f, true);
            SpawnBuilding(p, "OuterE_Ind2", "CityReal/Industrial/industrial-factory-building", new Vector3(380f, 0f, -40f), new Vector3(40f, 22f, 34f), 90f, true);
            SpawnBuilding(p, "OuterE_Apt1", "CityReal/Residential/brick-apartment-building", new Vector3(380f, 0f, -122f), new Vector3(36f, 28f, 32f), -90f, true);
            SpawnBuilding(p, "OuterE_Tower1", "CityReal/Towers/modern-office-skyscraper", new Vector3(380f, 0f, -228f), new Vector3(36f, 48f, 32f), 180f, true);
            SpawnBuilding(p, "OuterE_CornerS", "CityReal/Residential/city-block-corner-building", new Vector3(380f, 0f, -380f), new Vector3(38f, 28f, 34f), 0f, true);
        });

        SpawnChunkProps(cityRoot, "Extra_OuterWestBand", new Vector2(-380f, 120f), registerChunk, p =>
        {
            SpawnBuilding(p, "OuterW_Tower1", "CityReal/Towers/glass-skyscraper-tower", new Vector3(-380f, 0f, 122f), new Vector3(36f, 52f, 32f), 90f, true);
            SpawnBuilding(p, "OuterW_Apt1", "CityReal/Residential/downtown-storefront-row", new Vector3(-380f, 0f, 228f), new Vector3(38f, 22f, 32f), 90f, true);
            SpawnBuilding(p, "OuterW_CornerN", "CityReal/Towers/brutalist-concrete-building", new Vector3(-380f, 0f, 380f), new Vector3(38f, 38f, 34f), 0f, true);
            SpawnBuilding(p, "OuterW_AptS", "CityReal/Residential/hong-kong-apartment-tower", new Vector3(-380f, 0f, -228f), new Vector3(36f, 46f, 32f), 90f, true);
            SpawnBuilding(p, "OuterW_CornerS", "CityReal/Commercial/concrete-parking-garage", new Vector3(-380f, 0f, -380f), new Vector3(40f, 22f, 34f), 180f, true);
        });
    }

    private static void PopulateAvenueTreeBoulevards(Transform cityRoot, Action<GameObject, Vector2> registerChunk)
    {
        // Markaziy shoh ko'chalar chetidagi yengil fotorealistik PBR daraxtlar (4 ta streamed chunk):
        string[] boulevardTrees =
        {
            "CityReal/Trees/large-green-oak-tree",
            "CityReal/Trees/tall-green-pine-tree",
            "CityReal/Trees/cypress-tree"
        };

        float[] zClusters = { -420f, -310f, -210f, -105f, 105f, 210f, 310f, 420f };
        for (int c = 0; c < zClusters.Length; c++)
        {
            float zBase = zClusters[c];
            int clusterIdx = c;
            SpawnChunkProps(cityRoot, $"AvenueTrees_NS_{c}", new Vector2(0f, zBase), registerChunk, p =>
            {
                for (int k = -1; k <= 1; k++)
                {
                    float z = zBase + k * 28f;
                    if (Mathf.Abs(z) < 18f || Mathf.Abs(Mathf.Abs(z) - 80f) < 16f || Mathf.Abs(Mathf.Abs(z) - 165f) < 16f || Mathf.Abs(Mathf.Abs(z) - 300f) < 16f || Mathf.Abs(Mathf.Abs(z) - 460f) < 16f || Mathf.Abs(z + 126f) < 14f) continue;
                    string path = boulevardTrees[(clusterIdx + k + 9) % boulevardTrees.Length];
                    SpawnTree(p, $"BlvdTreeL_{clusterIdx}_{k}", path, 7.2f, new Vector3(-11.5f, 0f, z), (k * 37f) % 360f);
                    SpawnTree(p, $"BlvdTreeR_{clusterIdx}_{k}", path, 7.2f, new Vector3( 11.5f, 0f, z), (k * 73f + 90f) % 360f);
                    if (k == 0)
                    {
                        SpawnProp(p, $"BlvdManhole_{clusterIdx}", "CityProps/PH/water_manhole_cover/water_manhole_cover_1k", 0.95f, new Vector3((clusterIdx % 2 == 0) ? -3.2f : 3.2f, 0.01f, z), (clusterIdx * 45f) % 360f, false);
                    }
                }
            });
        }

        // Markaziy ko'cha chetlarida qo'shimcha fotogrammetriya PBR tafsilotlari (yong'in zinasi, bochka pech, yashik, g'ildirak):
        SpawnChunkProps(cityRoot, "StreetDetail_RealPbr", new Vector2(0f, -40f), registerChunk, p =>
        {
            SpawnProp(p, "RealPbr_FireEscape_W", "CityProps/PH/modular_fire_escape/modular_fire_escape_1k", 6.5f, new Vector3(-17.8f, 0f, -44f), 90f, false);
            SpawnProp(p, "RealPbr_BarrelStove_E", "CityProps/PH/barrel_stove/barrel_stove_1k", 1.35f, new Vector3(13.8f, 0f, -38f), -25f, true);
            SpawnProp(p, "RealPbr_WoodCrate_E", "CityProps/PH/wooden_crate_01/wooden_crate_01_1k", 1.25f, new Vector3(15.2f, 0f, -36.5f), 18f, true);
            SpawnProp(p, "RealPbr_WheelRim_W", "CityProps/PH/rusted_wheel_rim_01/rusted_wheel_rim_01_1k", 0.68f, new Vector3(-13.4f, 0f, -52f), 60f, false);
            SpawnProp(p, "RealPbr_CementBag_W", "CityProps/PH/cement_bag/cement_bag_1k", 1.05f, new Vector3(-14.6f, 0f, -51.2f), -15f, false);
        });
    }

    private static void SpawnChunkProps(
        Transform cityRoot,
        string chunkName,
        Vector2 centerXZ,
        Action<GameObject, Vector2> registerChunk,
        Action<Transform> populateAction)
    {
        GameObject chunk = new GameObject("District_" + chunkName);
        chunk.transform.SetParent(cityRoot, false);
        chunk.transform.position = Vector3.zero;
        populateAction?.Invoke(chunk.transform);
        registerChunk?.Invoke(chunk, centerXZ);
    }

    private static void SpawnBuilding(Transform parent, string name, string resourcePath, Vector3 pos, Vector3 targetSize, float yawDeg, bool addCollider)
    {
        GameObject prefab = LoadCached(resourcePath);
        if (prefab == null) return;
        GameObject obj = RealisticPropHelper.SpawnFittedHorizontal(
            parent, name, prefab, targetSize, pos, yawDeg,
            worldSpace: true, groundBottom: true, uniformScale: true,
            alignLongestHorizontalToZ: false, addBoxCollider: addCollider, clampBoxCollider: true);
        if (obj != null)
        {
            bool disableShadow = (pos.x * pos.x + pos.z * pos.z) > 112f * 112f;
            EnableInstancingAndShadows(obj, !disableShadow, 0.008f);
        }
    }

    private static void SpawnTree(Transform parent, string name, string resourcePath, float heightMeters, Vector3 pos, float yawDeg)
    {
        GameObject prefab = LoadCached(resourcePath);
        if (prefab == null) return;
        GameObject obj = RealisticPropHelper.SpawnFittedByMaxDim(
            parent, name, prefab, heightMeters, pos, yawDeg,
            worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: false);
        if (obj != null)
        {
            NaturalizeTreeMaterials(obj);
            bool nearCenter = (pos.x * pos.x + pos.z * pos.z) <= 135f * 135f;
            EnableInstancingAndShadows(obj, castShadows: nearCenter, 0.028f);
        }
    }

    private static void NaturalizeTreeMaterials(GameObject treeObj)
    {
        Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Renderer[] rends = treeObj.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            Material[] srcMats = r.sharedMaterials;
            if (srcMats == null || srcMats.Length == 0) continue;
            Material[] outMats = new Material[srcMats.Length];
            bool changed = false;

            for (int m = 0; m < srcMats.Length; m++)
            {
                Material src = srcMats[m];
                if (src == null)
                {
                    outMats[m] = null;
                    continue;
                }
                if (!NaturalTreeMatCache.TryGetValue(src, out Material natural))
                {
                    Texture diffTex = src.mainTexture;
                    if (diffTex == null && src.HasProperty("_BaseMap")) diffTex = src.GetTexture("_BaseMap");
                    if (diffTex == null && src.HasProperty("baseColorTexture")) diffTex = src.GetTexture("baseColorTexture");

                    natural = litSh != null ? new Material(litSh) : new Material(src);
                    natural.name = src.name + "_NaturalGoldenHour";
                    // Yorqin "plastik/multfilm" yashil rangni oltin-shom tabiiy zaytun-o'rmon tusiga yumshatamiz:
                    Color tint = new Color(0.62f, 0.64f, 0.52f, 1f);
                    natural.color = tint;
                    if (natural.HasProperty("_BaseColor")) natural.SetColor("_BaseColor", tint);
                    if (diffTex != null)
                    {
                        natural.mainTexture = diffTex;
                        if (natural.HasProperty("_BaseMap")) natural.SetTexture("_BaseMap", diffTex);
                    }
                    if (natural.HasProperty("_Metallic")) natural.SetFloat("_Metallic", 0.0f);
                    if (natural.HasProperty("_Smoothness")) natural.SetFloat("_Smoothness", 0.09f);
                    if (natural.HasProperty("_Cull")) natural.SetFloat("_Cull", 0f);
                    natural.enableInstancing = true;
                    NaturalTreeMatCache[src] = natural;
                }
                outMats[m] = natural;
                changed = true;
            }
            if (changed) r.sharedMaterials = outMats;
        }
    }

    private static void EnableInstancingAndShadows(GameObject obj, bool castShadows, float lodCullRatio)
    {
        Renderer[] rends = obj.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            Material[] mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] != null) mats[m].enableInstancing = true;
            }
        }
        if (rends.Length > 0 && lodCullRatio > 0f)
        {
            LODGroup lod = obj.GetComponent<LODGroup>();
            if (lod == null) lod = obj.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(lodCullRatio, rends) });
            lod.RecalculateBounds();
        }
    }

    private static void SpawnProp(Transform parent, string name, string resourcePath, float maxDim, Vector3 pos, float yawDeg, bool addCollider)
    {
        GameObject prefab = LoadCached(resourcePath);
        if (prefab == null) return;
        RealisticPropHelper.SpawnFittedByMaxDim(
            parent, name, prefab, maxDim, pos, yawDeg,
            worldSpace: true, groundBottom: true, alignLongestHorizontalToZ: false, addBoxCollider: addCollider);
    }

    private static void SpawnVehicle(Transform parent, string name, string resourcePath, float lengthMeters, Vector3 pos, float yawDeg)
    {
        GameObject prefab = LoadCached(resourcePath);
        if (prefab == null) return;
        RealisticPropHelper.SpawnFittedVehicleByLength(
            parent, name, prefab, lengthMeters, pos, yawDeg,
            worldSpace: true, addBoxCollider: true, maxColliderHeight: 3.2f);
    }

    private static GameObject LoadCached(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath)) return null;
        if (PrefabCache.TryGetValue(resourcePath, out GameObject cached)) return cached;
        GameObject loaded = Resources.Load<GameObject>(resourcePath);
        PrefabCache[resourcePath] = loaded;
        return loaded;
    }

    private static Material BuildParkGrassMaterial()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(sh);
        Texture2D grassDiff = Resources.Load<Texture2D>("CityTextures/park_grass_diff");
        Texture2D grassNor = Resources.Load<Texture2D>("CityTextures/park_grass_nor");
        if (grassDiff != null)
        {
            mat.color = new Color(0.72f, 0.78f, 0.68f);
            mat.mainTexture = grassDiff;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", grassDiff);
            mat.SetTextureScale("_BaseMap", new Vector2(10f, 10f));
            TronEnvironmentBuilder.ApplyPbrMaps(mat, grassNor, null, new Vector2(10f, 10f), 0.65f);
        }
        else
        {
            mat.color = new Color(0.22f, 0.34f, 0.21f);
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.14f);
        return mat;
    }
}
